using Ledgerline.Domain.Common;
using Ledgerline.Domain.Portfolios;
using static Ledgerline.Domain.Tests.TestData;

namespace Ledgerline.Domain.Tests.Portfolios;

public sealed class PortfolioValueTests
{
    private static readonly Dictionary<Symbol, Money> NoPrices = [];

    [Fact]
    public void Total_value_is_cash_plus_positions_at_market_price()
    {
        var portfolio = PortfolioFixture.Holding(10, price: 100m);

        Assert.Equal(Usd(9_000m + 1_200m), portfolio.TotalValue(new Dictionary<Symbol, Money> { [Msft] = Usd(120m) }));
    }

    [Fact]
    public void Reserved_cash_and_shares_still_count()
    {
        var portfolio = PortfolioFixture.Holding(10, price: 100m);
        portfolio.Sell(4);
        portfolio.Buy(5);

        Assert.Equal(Usd(10_000m), portfolio.TotalValue(new Dictionary<Symbol, Money> { [Msft] = Usd(100m) }));
    }

    [Fact]
    public void A_position_without_a_price_is_valued_at_its_cost() =>
        Assert.Equal(Usd(10_000m), PortfolioFixture.Holding(10, price: 100m).TotalValue(NoPrices));

    [Fact]
    public void A_snapshot_belongs_to_the_whole_utc_minute()
    {
        var time = new DateTimeOffset(2026, 12, 29, 15, 4, 59, 999, TimeSpan.FromHours(1));

        var snapshot = ValueSnapshot.Take(PortfolioFixture.Funded(), NoPrices, time);

        Assert.Equal(new DateTimeOffset(2026, 12, 29, 14, 4, 0, TimeSpan.Zero), snapshot.TakenAt);
        Assert.Equal(TimeSpan.Zero, snapshot.TakenAt.Offset);
        Assert.Equal(Usd(10_000m), snapshot.Value);
    }
}
