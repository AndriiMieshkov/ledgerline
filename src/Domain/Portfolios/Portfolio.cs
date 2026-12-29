using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Portfolios;

/// <summary>
/// Cash and positions of one owner. The consistency boundary for money: an order reserves cash
/// (buy) or shares (sell) when placed, so open orders can never commit more than the portfolio holds.
/// </summary>
public sealed class Portfolio : AggregateRoot<PortfolioId>
{
    public const int MaxNameLength = 100;
    public const int MaxOwnerIdLength = 450;

    private readonly List<Position> _positions = [];

    private Portfolio(PortfolioId id, string ownerId, string name, Money cash, Money maxPositionValue, DateTimeOffset now)
        : base(id)
    {
        OwnerId = ownerId;
        Name = name;
        Cash = cash;
        ReservedCash = Money.Zero(cash.Currency);
        MaxPositionValue = maxPositionValue;
        CreatedAt = now;
    }

    // For EF Core materialisation only.
    private Portfolio()
        : base(default)
    {
        OwnerId = null!;
        Name = null!;
        Cash = null!;
        ReservedCash = null!;
        MaxPositionValue = null!;
    }

    public string OwnerId { get; private init; }

    public string Name { get; private set; }

    public Money Cash { get; private set; }

    /// <summary>Cash set aside for open buy orders.</summary>
    public Money ReservedCash { get; private set; }

    public Money AvailableCash => Cash - ReservedCash;

    /// <summary>Risk limit: the most a single position may be worth.</summary>
    public Money MaxPositionValue { get; private set; }

    public Currency Currency => Cash.Currency;

    public DateTimeOffset CreatedAt { get; private init; }

    public IReadOnlyCollection<Position> Positions => _positions.AsReadOnly();

    public static Portfolio Open(string ownerId, string name, Money openingCash, Money maxPositionValue, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(openingCash);
        ArgumentNullException.ThrowIfNull(maxPositionValue);

        if (string.IsNullOrWhiteSpace(ownerId) || ownerId.Length > MaxOwnerIdLength)
        {
            throw new DomainException(PortfolioErrors.OwnerRequired);
        }

        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length is 0 or > MaxNameLength)
        {
            throw new DomainException(PortfolioErrors.InvalidName);
        }

        if (openingCash.IsNegative)
        {
            throw new DomainException(PortfolioErrors.OpeningCashNegative);
        }

        if (maxPositionValue.Currency != openingCash.Currency || !maxPositionValue.IsPositive)
        {
            throw new DomainException(PortfolioErrors.InvalidPositionLimit);
        }

        return new Portfolio(PortfolioId.New(), ownerId, trimmedName, openingCash, maxPositionValue, now);
    }

    /// <summary>
    /// Cash plus every position at its market price. Reserved cash and shares count: they are still
    /// owned. A position without a price is valued at its average cost.
    /// </summary>
    public Money TotalValue(IReadOnlyDictionary<Symbol, Money> marketPrices)
    {
        ArgumentNullException.ThrowIfNull(marketPrices);
        return _positions.Aggregate(
            Cash, (total, position) => total + marketPrices.GetValueOrDefault(position.Symbol, position.AverageCost).Multiply(position.Quantity));
    }

    /// <summary>
    /// Creates an order after checking the rules that need the portfolio: cash on a buy (at the limit
    /// price, or the reference price for a market order), the position limit, and holdings on a sell.
    /// </summary>
    public Order PlaceOrder(
        Instrument instrument, OrderSide side, OrderType type, Quantity quantity, Money? limitPrice, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(quantity);

        if (instrument.Currency != Currency)
        {
            throw new DomainException(PortfolioErrors.InstrumentCurrencyMismatch);
        }

        var price = limitPrice ?? instrument.ReferencePrice;
        var reserved = side == OrderSide.Buy ? price * quantity : Money.Zero(Currency);

        // The factory validates the order's own shape (limit price rules) before any portfolio rule.
        var order = Order.Create(Id, instrument.Symbol, side, type, quantity, limitPrice, reserved, now);

        if (side == OrderSide.Buy)
        {
            ReserveCashFor(instrument.Symbol, quantity, price, reserved);
        }
        else
        {
            var position = Find(instrument.Symbol) ?? throw new DomainException(PortfolioErrors.InsufficientHoldings);
            position.Reserve(quantity);
        }

        return order;
    }

    public void FillOrder(Order order, Money price, DateTimeOffset now)
    {
        EnsureOwns(order);
        ArgumentNullException.ThrowIfNull(price);

        // Validate everything first so a failed fill leaves both aggregates unchanged.
        order.EnsureCanFill(price);
        var value = price * order.Quantity;

        if (order.Side == OrderSide.Buy)
        {
            if (value > AvailableCash + order.ReservedAmount)
            {
                throw new DomainException(PortfolioErrors.InsufficientCash);
            }

            ReservedCash -= order.ReservedAmount;
            Cash -= value;
            AddShares(order.Symbol, order.Quantity, price);
        }
        else
        {
            var position = Find(order.Symbol) ?? throw new DomainException(PortfolioErrors.InsufficientHoldings);
            position.Remove(order.Quantity);
            if (position.IsClosed)
            {
                _positions.Remove(position);
            }

            Cash += value;
        }

        order.Fill(price, now);
    }

    public void CancelOrder(Order order, DateTimeOffset now)
    {
        EnsureOwns(order);
        order.Cancel(now);
        ReleaseReservation(order);
    }

    public void RejectOrder(Order order, string reasonCode, DateTimeOffset now)
    {
        EnsureOwns(order);
        order.Reject(reasonCode, now);
        ReleaseReservation(order);
    }

    private void ReserveCashFor(Symbol symbol, Quantity quantity, Money price, Money cost)
    {
        if (cost > AvailableCash)
        {
            throw new DomainException(PortfolioErrors.InsufficientCash);
        }

        var heldAfter = (Find(symbol)?.Quantity ?? 0) + quantity.Value;
        if (price.Multiply(heldAfter) > MaxPositionValue)
        {
            throw new DomainException(PortfolioErrors.PositionLimitExceeded);
        }

        ReservedCash += cost;
    }

    private void AddShares(Symbol symbol, Quantity quantity, Money price)
    {
        var position = Find(symbol);
        if (position is null)
        {
            _positions.Add(new Position(symbol, quantity, price));
        }
        else
        {
            position.Add(quantity, price);
        }
    }

    private void ReleaseReservation(Order order)
    {
        if (order.Side == OrderSide.Buy)
        {
            ReservedCash -= order.ReservedAmount;
        }
        else
        {
            Find(order.Symbol)?.Release(order.Quantity);
        }
    }

    private Position? Find(Symbol symbol) => _positions.Find(p => p.Symbol == symbol);

    private void EnsureOwns(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (order.PortfolioId != Id)
        {
            throw new DomainException(PortfolioErrors.OrderNotInPortfolio);
        }
    }
}
