using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Alerts;

public static class PriceAlertErrors
{
    public static readonly DomainError InvalidOwner =
        new("alert.invalid_owner", "An alert needs an owner.");

    public static readonly DomainError PriceMustBePositive =
        new("alert.price_must_be_positive", "The alert price must be greater than zero.");

    public static readonly DomainError AlreadyReached =
        new("alert.already_reached", "The price has already reached this level.");
}
