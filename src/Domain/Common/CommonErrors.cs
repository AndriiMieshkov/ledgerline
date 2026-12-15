using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Common;

public static class CommonErrors
{
    public static readonly DomainError InvalidCurrency =
        new("money.invalid_currency", "Currency must be a three-letter ISO 4217 code.");

    public static readonly DomainError AmountOutOfRange =
        new("money.amount_out_of_range", "Amount is outside the supported range.");

    public static readonly DomainError CurrencyMismatch =
        new("money.currency_mismatch", "Amounts in different currencies cannot be combined.");

    public static readonly DomainError InvalidQuantity =
        new("quantity.invalid", $"Quantity must be a whole number between 1 and {Quantity.MaxValue}.");

    public static readonly DomainError InvalidSymbol =
        new("symbol.invalid", "Symbol must start with a letter and contain up to 12 letters, digits, dots or dashes.");
}
