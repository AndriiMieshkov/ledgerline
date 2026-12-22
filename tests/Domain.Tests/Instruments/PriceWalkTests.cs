using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using static Ledgerline.Domain.Tests.TestData;

namespace Ledgerline.Domain.Tests.Instruments;

public sealed class PriceWalkTests
{
    [Fact]
    public void Same_seed_gives_the_same_prices()
    {
        Assert.Equal(Prices(seed: 42), Prices(seed: 42));
        Assert.NotEqual(Prices(seed: 42), Prices(seed: 43));

        static List<Money> Prices(int seed)
        {
            var walk = new PriceWalk(0.01m, new Random(seed));
            var price = Usd(100m);
            return [.. Enumerable.Range(0, 20).Select(_ => price = walk.Next(price))];
        }
    }

    [Theory]
    [InlineData(0.0, 99)]
    [InlineData(0.5, 100)]
    [InlineData(0.75, 100.5)]
    public void A_step_moves_the_price_by_at_most_the_configured_share(double sample, decimal expected)
    {
        var walk = new PriceWalk(0.01m, new FixedRandom(sample));

        Assert.Equal(Usd(expected), walk.Next(Usd(100m)));
    }

    [Fact]
    public void Prices_are_rounded_by_the_money_rule()
    {
        var walk = new PriceWalk(0.01m, new FixedRandom(0.75));

        // 1.2345 * 1.005 = 1.2406725
        Assert.Equal(Usd(1.2407m), walk.Next(Usd(1.2345m)));
    }

    [Fact]
    public void A_price_never_falls_below_the_floor()
    {
        var walk = new PriceWalk(0.5m, new FixedRandom(0.0));
        var price = Usd(1m);

        for (var i = 0; i < 100; i++)
        {
            price = walk.Next(price);
        }

        Assert.Equal(Usd(PriceWalk.Floor), price);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.1)]
    [InlineData(1)]
    public void The_largest_move_must_be_a_share_between_zero_and_one(decimal maxMove)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PriceWalk(maxMove, new Random(1)));
    }

    private sealed class FixedRandom(double sample) : Random
    {
        public override double NextDouble() => sample;
    }
}
