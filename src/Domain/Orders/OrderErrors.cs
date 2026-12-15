using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Orders;

public static class OrderErrors
{
    public const string InvalidTransitionCode = "order.invalid_transition";

    public static readonly DomainError LimitPriceRequired =
        new("order.limit_price_required", "A limit order needs a limit price.");

    public static readonly DomainError LimitPriceNotAllowed =
        new("order.limit_price_not_allowed", "A market order must not have a limit price.");

    public static readonly DomainError PriceMustBePositive =
        new("order.price_must_be_positive", "Prices must be greater than zero.");

    public static readonly DomainError FillPriceBreaksLimit =
        new("order.fill_price_breaks_limit", "The fill price is worse than the order's limit price.");

    public static DomainError InvalidTransition(OrderStatus from, string action) =>
        new(InvalidTransitionCode, $"An order in status {from} cannot {action.ToLowerInvariant()}.");
}
