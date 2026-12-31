using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Infrastructure.Persistence;

namespace Ledgerline.Infrastructure.Identity;

/// <summary>
/// A demo portfolio that looks used: bought over the past week through the normal domain rules, with
/// the values a running recorder would have stored. The past prices are simulated like the live ones:
/// a random walk back from today's price, so the history meets the present without a jump.
/// </summary>
internal static class DemoPortfolio
{
    /// <param name="Symbol">What was bought.</param>
    /// <param name="Quantity">How many shares.</param>
    /// <param name="DaysAgo">When, so the purchases are spread over the week.</param>
    internal sealed record Purchase(string Symbol, int Quantity, double DaysAgo);

    private static readonly TimeSpan History = TimeSpan.FromDays(7);
    private static readonly TimeSpan Recent = TimeSpan.FromHours(1);

    /// <summary>The same <paramref name="seed"/> repeats the same price path on every fresh database.</summary>
    public static void Add(
        LedgerlineDbContext db, string ownerId, string name, IReadOnlyList<Purchase> purchases,
        IReadOnlyList<Instrument> instruments, int seed, DateTimeOffset now)
    {
        var times = Times(now);
        var market = purchases.ToDictionary(p => p.Symbol, p => instruments.Single(i => i.Symbol.Value == p.Symbol));
        var paths = PricePaths([.. market.Values], times, new Random(seed));

        var portfolio = Portfolio.Open(ownerId, name, Money.Of(100_000m, Currency.Usd), Money.Of(50_000m, Currency.Usd), times[0]);
        db.Portfolios.Add(portfolio);

        var waiting = new Queue<Purchase>(purchases.OrderByDescending(p => p.DaysAgo));
        for (var i = 0; i < times.Count; i++)
        {
            while (waiting.TryPeek(out var next) && times[i] >= now - TimeSpan.FromDays(next.DaysAgo))
            {
                waiting.Dequeue();
                var instrument = market[next.Symbol];
                db.Orders.Add(Buy(portfolio, instrument, paths[instrument.Symbol][i], next.Quantity, times[i]));
            }

            // One order the buyer gave up on and one still waiting, so every state shows in the history.
            if (i == times.Count / 2)
            {
                var cancelled = LimitBuy(portfolio, market[purchases[0].Symbol], paths, i, times[i]);
                portfolio.CancelOrder(cancelled, times[i + 1]);
                db.Orders.Add(cancelled);
            }
            else if (i == times.Count - 1)
            {
                db.Orders.Add(LimitBuy(portfolio, market[purchases[^1].Symbol], paths, i, times[i]));
            }

            var step = i;
            db.ValueSnapshots.Add(ValueSnapshot.Take(portfolio, paths.ToDictionary(p => p.Key, p => p.Value[step]), times[i]));
        }
    }

    /// <summary>Oldest first: every ten minutes, then every minute of the last hour. The recorder takes over now.</summary>
    private static List<DateTimeOffset> Times(DateTimeOffset now)
    {
        var minute = ValueSnapshot.Minute(now);
        List<DateTimeOffset> times = [];
        for (var age = History - TimeSpan.FromMinutes(10); age > Recent; age -= TimeSpan.FromMinutes(10))
        {
            times.Add(minute - age);
        }

        for (var age = Recent; age > TimeSpan.Zero; age -= TimeSpan.FromMinutes(1))
        {
            times.Add(minute - age);
        }

        return times;
    }

    private static Dictionary<Symbol, Money[]> PricePaths(IReadOnlyList<Instrument> instruments, List<DateTimeOffset> times, Random random)
    {
        var perMinute = new PriceWalk(0.0008m, random);
        var perTenMinutes = new PriceWalk(0.0025m, random);
        return instruments.ToDictionary(i => i.Symbol, instrument =>
        {
            var path = new Money[times.Count];
            var price = instrument.ReferencePrice;
            for (var i = times.Count - 1; i >= 0; i--)
            {
                var isRecent = times[^1] - times[i] < Recent;
                price = (isRecent ? perMinute : perTenMinutes).Next(price);
                path[i] = price;
            }

            return path;
        });
    }

    /// <summary>Accepted, but 4% under the price of that moment, so it rests.</summary>
    private static Order LimitBuy(
        Portfolio portfolio, Instrument instrument, Dictionary<Symbol, Money[]> paths, int step, DateTimeOffset at)
    {
        var then = Instrument.Create(instrument.Symbol, instrument.Name, paths[instrument.Symbol][step]);
        var limit = Money.Of(decimal.Round(then.ReferencePrice.Amount * 0.96m, 2), then.ReferencePrice.Currency);
        var order = portfolio.PlaceOrder(then, OrderSide.Buy, OrderType.Limit, Quantity.Of(10), limit, at);
        order.Accept(at);
        return order;
    }

    private static Order Buy(Portfolio portfolio, Instrument instrument, Money price, int quantity, DateTimeOffset at)
    {
        // A copy at the past price; the tracked instrument keeps today's.
        var then = Instrument.Create(instrument.Symbol, instrument.Name, price);
        var order = portfolio.PlaceOrder(then, OrderSide.Buy, OrderType.Market, Quantity.Of(quantity), null, at);
        order.Accept(at);
        PaperExecution.TryFill(portfolio, order, then, at);
        return order;
    }
}
