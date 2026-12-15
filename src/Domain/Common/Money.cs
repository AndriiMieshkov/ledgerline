using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Common;

/// <summary>
/// An amount in one currency. Always <see cref="decimal"/>, never floating point, and always
/// rounded by the single rule below so that every stored and compared value agrees.
/// </summary>
public sealed record Money : IComparable<Money>
{
    /// <summary>Decimal places kept; matches the <c>decimal(18,4)</c> column.</summary>
    public const int Scale = 4;

    /// <summary>The largest absolute amount a <c>decimal(18,4)</c> column holds.</summary>
    public const decimal MaxAmount = 99_999_999_999_999.9999m;

    private Money(decimal amount, Currency currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public Currency Currency { get; }

    public bool IsZero => Amount == 0m;

    public bool IsPositive => Amount > 0m;

    public bool IsNegative => Amount < 0m;

    /// <summary>Creates money, rounding half to even (banker's rounding) at <see cref="Scale"/> places.</summary>
    public static Money Of(decimal amount, Currency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);

        var rounded = Math.Round(amount, Scale, MidpointRounding.ToEven);
        if (Math.Abs(rounded) > MaxAmount)
        {
            throw new DomainException(CommonErrors.AmountOutOfRange);
        }

        return new Money(rounded, currency);
    }

    public static Money Zero(Currency currency) => Of(0m, currency);

    public Money Add(Money other) => Of(Amount + SameCurrency(other).Amount, Currency);

    public Money Subtract(Money other) => Of(Amount - SameCurrency(other).Amount, Currency);

    public Money Multiply(decimal factor) => Of(Amount * factor, Currency);

    public Money Multiply(Quantity quantity)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        return Multiply(quantity.Value);
    }

    public int CompareTo(Money? other) => other is null ? 1 : Amount.CompareTo(SameCurrency(other).Amount);

    public static Money operator +(Money left, Money right) => left.Add(right);

    public static Money operator -(Money left, Money right) => left.Subtract(right);

    public static Money operator *(Money money, Quantity quantity) => money.Multiply(quantity);

    public static bool operator <(Money left, Money right) => left.CompareTo(right) < 0;

    public static bool operator >(Money left, Money right) => left.CompareTo(right) > 0;

    public static bool operator <=(Money left, Money right) => left.CompareTo(right) <= 0;

    public static bool operator >=(Money left, Money right) => left.CompareTo(right) >= 0;

    public override string ToString() => $"{Amount:0.0000} {Currency}";

    private Money SameCurrency(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other.Currency != Currency)
        {
            throw new DomainException(CommonErrors.CurrencyMismatch);
        }

        return other;
    }
}
