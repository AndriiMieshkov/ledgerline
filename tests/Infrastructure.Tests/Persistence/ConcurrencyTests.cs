using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Microsoft.EntityFrameworkCore;
using static Ledgerline.Infrastructure.Tests.TestData;

namespace Ledgerline.Infrastructure.Tests.Persistence;

public sealed class ConcurrencyTests(SqlServerFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Stale_portfolio_is_a_concurrency_conflict()
    {
        var id = await SavePortfolioAsync(holdingMsft: 0);

        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var a = await first.Portfolios.SingleAsync(p => p.Id == id, Ct);
        var b = await second.Portfolios.SingleAsync(p => p.Id == id, Ct);

        first.Orders.Add(a.BuyMsft(await first.MsftAsync(), 10));
        await first.SaveChangesAsync(Ct);

        second.Orders.Add(b.BuyMsft(await second.MsftAsync(), 10));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Two_sells_reserving_the_same_shares_conflict_on_the_position()
    {
        var id = await SavePortfolioAsync(holdingMsft: 10);

        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var a = await first.Portfolios.SingleAsync(p => p.Id == id, Ct);
        var b = await second.Portfolios.SingleAsync(p => p.Id == id, Ct);

        // Each sell alone is valid; together they would sell 16 of 10 shares.
        first.Orders.Add(Sell(a, await first.MsftAsync(), 8));
        await first.SaveChangesAsync(Ct);

        second.Orders.Add(Sell(b, await second.MsftAsync(), 8));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Ct));
    }

    private static Order Sell(Portfolio portfolio, Domain.Instruments.Instrument instrument, int quantity) =>
        portfolio.PlaceOrder(instrument, OrderSide.Sell, OrderType.Limit, Domain.Common.Quantity.Of(quantity), Usd(420m), Now);

    private async Task<PortfolioId> SavePortfolioAsync(int holdingMsft)
    {
        await using var context = database.CreateContext();
        var portfolio = NewPortfolio();
        if (holdingMsft > 0)
        {
            var buy = portfolio.BuyMsft(await context.MsftAsync(), holdingMsft);
            buy.Accept(Now);
            portfolio.FillOrder(buy, Usd(420m), Now);
            context.Orders.Add(buy);
        }

        context.Portfolios.Add(portfolio);
        await context.SaveChangesAsync(Ct);
        return portfolio.Id;
    }
}
