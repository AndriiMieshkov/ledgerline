using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Common;

/// <summary>An ISO 4217 currency code, always three upper-case letters.</summary>
public sealed record Currency
{
    public static readonly Currency Usd = new("USD");
    public static readonly Currency Eur = new("EUR");
    public static readonly Currency Pln = new("PLN");

    private Currency(string code) => Code = code;

    public string Code { get; }

    public static Currency Of(string code)
    {
        var normalized = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalized.Length != 3 || !normalized.All(char.IsAsciiLetterUpper))
        {
            throw new DomainException(CommonErrors.InvalidCurrency);
        }

        return new Currency(normalized);
    }

    public override string ToString() => Code;
}
