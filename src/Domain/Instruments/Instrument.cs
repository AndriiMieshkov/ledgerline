using Ledgerline.Domain.Common;
using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Instruments;

/// <summary>
/// Reference data for a tradable security. The reference price prices market orders for the cash
/// check; the price simulator (week 2) keeps it current.
/// </summary>
public sealed class Instrument : Entity<Symbol>
{
    public const int MaxNameLength = 100;

    // Stored as a plain decimal: the currency is the instrument's own, so it is never repeated.
    private decimal _referencePrice;

    private Instrument(Symbol symbol, string name, Currency currency, decimal referencePrice)
        : base(symbol)
    {
        Name = name;
        Currency = currency;
        _referencePrice = referencePrice;
    }

    // For EF Core materialisation only.
    private Instrument()
        : base(null!)
    {
        Name = null!;
        Currency = null!;
    }

    public Symbol Symbol => Id;

    public string Name { get; private set; }

    public Currency Currency { get; private init; }

    public Money ReferencePrice => Money.Of(_referencePrice, Currency);

    public static Instrument Create(Symbol symbol, string name, Money referencePrice)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        ArgumentNullException.ThrowIfNull(referencePrice);

        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > MaxNameLength)
        {
            throw new DomainException(InstrumentErrors.InvalidName);
        }

        EnsurePositive(referencePrice);
        return new Instrument(symbol, trimmed, referencePrice.Currency, referencePrice.Amount);
    }

    public void UpdateReferencePrice(Money price)
    {
        ArgumentNullException.ThrowIfNull(price);

        _ = ReferencePrice + price; // throws on a currency mismatch
        EnsurePositive(price);
        _referencePrice = price.Amount;
    }

    private static void EnsurePositive(Money price)
    {
        if (!price.IsPositive)
        {
            throw new DomainException(InstrumentErrors.InvalidReferencePrice);
        }
    }
}
