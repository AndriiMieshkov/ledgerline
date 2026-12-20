using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Portfolios;

namespace Ledgerline.Domain.Orders;

/// <summary>
/// Domain service for paper trading: there is no exchange, so an order that is marketable at the
/// instrument's reference price fills at once at that price. A market order is always marketable;
/// a buy limit is when the reference is at or below the limit, a sell limit when it is at or above.
/// Other limit orders stay open, with their cash or shares still reserved.
/// </summary>
public static class PaperExecution
{
    public static bool IsMarketable(Order order, Money referencePrice)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(referencePrice);

        return order.LimitPrice is not { } limit
            || (order.Side == OrderSide.Buy ? referencePrice <= limit : referencePrice >= limit);
    }

    /// <summary>Fills <paramref name="order"/> at the reference price when it is marketable; returns whether it did.</summary>
    public static bool TryFill(Portfolio portfolio, Order order, Instrument instrument, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(portfolio);
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(instrument);

        if (instrument.Symbol != order.Symbol)
        {
            throw new ArgumentException("The instrument is not the one the order trades.", nameof(instrument));
        }

        if (!IsMarketable(order, instrument.ReferencePrice))
        {
            return false;
        }

        portfolio.FillOrder(order, instrument.ReferencePrice, now);
        return true;
    }
}
