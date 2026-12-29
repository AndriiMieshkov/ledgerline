using Ledgerline.Domain.Common;

namespace Ledgerline.Domain.Portfolios;

/// <summary>
/// What a portfolio was worth at one minute. The history behind the value chart: written once by the
/// recorder, never changed, and deleted when it is older than any range the chart offers.
/// </summary>
public sealed class ValueSnapshot
{
    private ValueSnapshot(PortfolioId portfolioId, DateTimeOffset takenAt, Money value)
    {
        PortfolioId = portfolioId;
        TakenAt = takenAt;
        Value = value;
    }

    // For EF Core materialisation only.
    private ValueSnapshot()
    {
        Value = null!;
    }

    public PortfolioId PortfolioId { get; private init; }

    /// <summary>Whole minutes, in UTC: a portfolio has at most one snapshot per minute.</summary>
    public DateTimeOffset TakenAt { get; private init; }

    public Money Value { get; private init; }

    public static ValueSnapshot Take(Portfolio portfolio, IReadOnlyDictionary<Symbol, Money> marketPrices, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(portfolio);
        return new ValueSnapshot(portfolio.Id, Minute(now), portfolio.TotalValue(marketPrices));
    }

    /// <summary>The minute a snapshot taken at <paramref name="time"/> belongs to.</summary>
    public static DateTimeOffset Minute(DateTimeOffset time)
    {
        var utc = time.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMinute));
    }
}
