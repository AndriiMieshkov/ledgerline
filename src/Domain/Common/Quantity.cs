using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Common;

/// <summary>A whole, positive number of units of an instrument.</summary>
public sealed record Quantity
{
    public const int MaxValue = 1_000_000_000;

    private Quantity(int value) => Value = value;

    public int Value { get; }

    public static Quantity Of(int value)
    {
        if (value is <= 0 or > MaxValue)
        {
            throw new DomainException(CommonErrors.InvalidQuantity);
        }

        return new Quantity(value);
    }

    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
