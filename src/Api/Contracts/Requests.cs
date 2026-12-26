using Ledgerline.Domain.Alerts;
using Ledgerline.Domain.Orders;

namespace Ledgerline.Api.Contracts;

// Explicit request contracts: only these fields can be bound, never an entity (no mass assignment).
// `required` members make a missing field a 400 instead of a silent default such as Side = Buy.

public sealed record PlaceOrderRequest
{
    public required Guid PortfolioId { get; init; }

    public required string Symbol { get; init; }

    public required OrderSide Side { get; init; }

    public required OrderType Type { get; init; }

    public required int Quantity { get; init; }

    /// <summary>Required for limit orders, absent for market orders.</summary>
    public decimal? LimitPrice { get; init; }
}

public sealed record CreateAlertRequest
{
    public required string Symbol { get; init; }

    public required AlertDirection Direction { get; init; }

    /// <summary>In the instrument's currency.</summary>
    public required decimal TargetPrice { get; init; }
}

public sealed record CancelOrderRequest
{
    /// <summary>The order version from the last read; a stale version returns 409.</summary>
    public required string Version { get; init; }
}
