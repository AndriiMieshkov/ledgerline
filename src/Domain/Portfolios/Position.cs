using Ledgerline.Domain.Common;
using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Portfolios;

/// <summary>
/// Shares of one instrument held in a portfolio. Part of the <see cref="Portfolio"/> aggregate and
/// changed only through it. A position exists only while it holds at least one share.
/// </summary>
public sealed class Position : Entity<Symbol>
{
    internal Position(Symbol symbol, Quantity quantity, Money averageCost)
        : base(symbol)
    {
        Quantity = quantity.Value;
        AverageCost = averageCost;
    }

    // For EF Core materialisation only.
    private Position()
        : base(null!)
    {
        AverageCost = null!;
    }

    public Symbol Symbol => Id;

    public int Quantity { get; private set; }

    /// <summary>Shares promised to open sell orders.</summary>
    public int ReservedQuantity { get; private set; }

    public int AvailableQuantity => Quantity - ReservedQuantity;

    public Money AverageCost { get; private set; }

    internal bool IsClosed => Quantity == 0;

    internal void Add(Quantity quantity, Money price)
    {
        var newQuantity = Quantity + quantity.Value;
        var totalCost = AverageCost.Multiply(Quantity) + price * quantity;

        AverageCost = Money.Of(totalCost.Amount / newQuantity, totalCost.Currency);
        Quantity = newQuantity;
    }

    internal void Reserve(Quantity quantity)
    {
        if (quantity.Value > AvailableQuantity)
        {
            throw new DomainException(PortfolioErrors.InsufficientHoldings);
        }

        ReservedQuantity += quantity.Value;
    }

    internal void Release(Quantity quantity) =>
        ReservedQuantity = Math.Max(0, ReservedQuantity - quantity.Value);

    /// <summary>Removes reserved shares that a sell has filled.</summary>
    internal void Remove(Quantity quantity)
    {
        Release(quantity);
        Quantity -= quantity.Value;
    }
}
