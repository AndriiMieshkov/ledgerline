using Ledgerline.Domain.Common;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Orders;

/// <summary>
/// An instruction to buy or sell. Created only through <see cref="Portfolio.PlaceOrder"/>, which
/// checks cash and holdings first; fills, cancels and rejects also go through the portfolio so
/// that cash and positions change in step with the order.
/// </summary>
public sealed class Order : AggregateRoot<OrderId>
{
    public const int MaxRejectionCodeLength = 64;

    private Order(
        OrderId id, PortfolioId portfolioId, Symbol symbol, OrderSide side, OrderType type, Quantity quantity,
        Money? limitPrice, Money reservedAmount, DateTimeOffset createdAt)
        : base(id)
    {
        PortfolioId = portfolioId;
        Symbol = symbol;
        Side = side;
        Type = type;
        Quantity = quantity;
        LimitPrice = limitPrice;
        ReservedAmount = reservedAmount;
        Status = OrderStatus.New;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    // For EF Core materialisation only.
    private Order()
        : base(default)
    {
        Symbol = null!;
        Quantity = null!;
        ReservedAmount = null!;
    }

    public PortfolioId PortfolioId { get; private init; }

    public Symbol Symbol { get; private init; }

    public OrderSide Side { get; private init; }

    public OrderType Type { get; private init; }

    public Quantity Quantity { get; private init; }

    public Money? LimitPrice { get; private init; }

    /// <summary>Cash the portfolio set aside for this order; zero for sells.</summary>
    public Money ReservedAmount { get; private init; }

    public OrderStatus Status { get; private set; }

    public Money? FillPrice { get; private set; }

    public string? RejectionCode { get; private set; }

    public DateTimeOffset CreatedAt { get; private init; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool IsOpen => Status is OrderStatus.New or OrderStatus.Accepted;

    private OrderState State => OrderState.For(Status);

    /// <summary>Factory method: an order is valid from the moment it exists.</summary>
    internal static Order Create(
        PortfolioId portfolioId, Symbol symbol, OrderSide side, OrderType type, Quantity quantity,
        Money? limitPrice, Money reservedAmount, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        ArgumentNullException.ThrowIfNull(quantity);
        ArgumentNullException.ThrowIfNull(reservedAmount);

        switch (type)
        {
            case OrderType.Limit when limitPrice is null:
                throw new DomainException(OrderErrors.LimitPriceRequired);
            case OrderType.Market when limitPrice is not null:
                throw new DomainException(OrderErrors.LimitPriceNotAllowed);
        }

        if (limitPrice is { IsPositive: false })
        {
            throw new DomainException(OrderErrors.PriceMustBePositive);
        }

        var order = new Order(OrderId.New(), portfolioId, symbol, side, type, quantity, limitPrice, reservedAmount, now);
        order.Raise(new OrderPlaced(order.Id, portfolioId, symbol, side, type, quantity, now));
        return order;
    }

    public void Accept(DateTimeOffset now)
    {
        MoveTo(State.Accept(), now);
        Raise(new OrderAccepted(Id, PortfolioId, now));
    }

    /// <summary>Checks a fill without changing anything, so the portfolio can validate first and then apply.</summary>
    internal void EnsureCanFill(Money price)
    {
        ArgumentNullException.ThrowIfNull(price);

        State.Fill();
        if (!price.IsPositive)
        {
            throw new DomainException(OrderErrors.PriceMustBePositive);
        }

        if (LimitPrice is not null && (Side == OrderSide.Buy ? price > LimitPrice : price < LimitPrice))
        {
            throw new DomainException(OrderErrors.FillPriceBreaksLimit);
        }

        if (LimitPrice is null && price.Currency != ReservedAmount.Currency)
        {
            throw new DomainException(CommonErrors.CurrencyMismatch);
        }
    }

    internal void Fill(Money price, DateTimeOffset now)
    {
        EnsureCanFill(price);
        MoveTo(State.Fill(), now);
        FillPrice = price;
        Raise(new OrderFilled(Id, PortfolioId, Symbol, Side, Quantity, price, now));
    }

    internal void Cancel(DateTimeOffset now)
    {
        MoveTo(State.Cancel(), now);
        Raise(new OrderCancelled(Id, PortfolioId, now));
    }

    internal void Reject(string reasonCode, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reasonCode);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(reasonCode.Length, MaxRejectionCodeLength);

        MoveTo(State.Reject(), now);
        RejectionCode = reasonCode;
        Raise(new OrderRejected(Id, PortfolioId, reasonCode, now));
    }

    private void MoveTo(OrderStatus next, DateTimeOffset now)
    {
        Status = next;
        UpdatedAt = now;
    }
}
