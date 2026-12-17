namespace Ledgerline.Application.Common;

public static class ApplicationErrors
{
    public static readonly Error PortfolioNotFound = Error.NotFound("portfolio.not_found", "The portfolio was not found.");

    public static readonly Error OrderNotFound = Error.NotFound("order.not_found", "The order was not found.");

    public static readonly Error UnknownInstrument = Error.Rule("order.unknown_instrument", "The symbol is not a tradable instrument.");

    public static readonly Error IdempotencyKeyReused = Error.Rule(
        "idempotency.key_reused", "This idempotency key was already used with a different request.");
}
