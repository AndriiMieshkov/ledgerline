using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Common;

/// <summary>A ticker such as <c>MSFT</c> or <c>BRK.B</c>: starts with a letter, up to 12 characters.</summary>
public sealed record Symbol
{
    public const int MaxLength = 12;

    private Symbol(string value) => Value = value;

    public string Value { get; }

    public static Symbol Of(string value)
    {
        var normalized = value?.Trim().ToUpperInvariant() ?? string.Empty;
        var valid = normalized.Length is > 0 and <= MaxLength
                    && char.IsAsciiLetterUpper(normalized[0])
                    && normalized.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c is '.' or '-');

        if (!valid)
        {
            throw new DomainException(CommonErrors.InvalidSymbol);
        }

        return new Symbol(normalized);
    }

    public override string ToString() => Value;
}
