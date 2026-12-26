using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Alerts;

/// <summary>Which way the price must move to reach the target. Both include the target itself.</summary>
public enum AlertDirection
{
    Above,
    Below,
}

/// <summary>
/// A user's request to be told once when a price reaches a target. It starts on the far side of the
/// target, so an active alert whose target is reached always means the price crossed it.
/// </summary>
public sealed class PriceAlert : AggregateRoot<PriceAlertId>
{
    public const int MaxPerOwner = 20;

    private PriceAlert(
        PriceAlertId id, string ownerId, Symbol symbol, AlertDirection direction, Money targetPrice, DateTimeOffset createdAt)
        : base(id)
    {
        OwnerId = ownerId;
        Symbol = symbol;
        Direction = direction;
        TargetPrice = targetPrice;
        CreatedAt = createdAt;
    }

    // For EF Core materialisation only.
    private PriceAlert()
        : base(default)
    {
        OwnerId = null!;
        Symbol = null!;
        TargetPrice = null!;
    }

    public string OwnerId { get; private init; }

    public Symbol Symbol { get; private init; }

    public AlertDirection Direction { get; private init; }

    public Money TargetPrice { get; private init; }

    public DateTimeOffset CreatedAt { get; private init; }

    /// <summary>When the price reached the target; <c>null</c> while the alert is active.</summary>
    public DateTimeOffset? TriggeredAt { get; private set; }

    /// <summary>The price that triggered the alert, which may lie beyond the target.</summary>
    public Money? TriggeredPrice { get; private set; }

    public bool IsActive => TriggeredAt is null;

    public static PriceAlert Create(string ownerId, Instrument instrument, AlertDirection direction, decimal targetPrice, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        if (string.IsNullOrWhiteSpace(ownerId) || ownerId.Length > Portfolio.MaxOwnerIdLength)
        {
            throw new DomainException(PriceAlertErrors.InvalidOwner);
        }

        var target = Money.Of(targetPrice, instrument.Currency);
        if (!target.IsPositive)
        {
            throw new DomainException(PriceAlertErrors.PriceMustBePositive);
        }

        var alert = new PriceAlert(PriceAlertId.New(), ownerId, instrument.Symbol, direction, target, now);
        return alert.IsReachedBy(instrument.ReferencePrice)
            ? throw new DomainException(PriceAlertErrors.AlreadyReached)
            : alert;
    }

    /// <summary>Triggers the alert if <paramref name="price"/> reaches its target. An alert triggers once.</summary>
    public bool TryTrigger(Money price, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(price);
        if (!IsActive || !IsReachedBy(price))
        {
            return false;
        }

        TriggeredAt = now;
        TriggeredPrice = price;
        return true;
    }

    private bool IsReachedBy(Money price) =>
        Direction == AlertDirection.Above ? price.CompareTo(TargetPrice) >= 0 : price.CompareTo(TargetPrice) <= 0;
}
