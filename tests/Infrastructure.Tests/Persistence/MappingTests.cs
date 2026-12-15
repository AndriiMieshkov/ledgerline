using Ledgerline.Domain.Common;
using Ledgerline.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using static Ledgerline.Infrastructure.Tests.TestData;

namespace Ledgerline.Infrastructure.Tests.Persistence;

public sealed class MappingTests(SqlServerFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migrations_match_the_model()
    {
        await using var context = database.CreateContext();

        Assert.False(context.Database.HasPendingModelChanges(), "Run dotnet ef migrations add: the model has changed.");
        Assert.Empty(await context.Database.GetPendingMigrationsAsync(Ct));
    }

    [Fact]
    public async Task Seed_data_provides_instruments_with_reference_prices()
    {
        await using var context = database.CreateContext();

        var msft = await context.MsftAsync();

        Assert.True(await context.Instruments.CountAsync(Ct) >= 8);
        Assert.Equal(Usd(420m), msft.ReferencePrice);
    }

    [Fact]
    public async Task Portfolio_round_trips_with_positions_cash_and_reservations()
    {
        Guid id;
        await using (var context = database.CreateContext())
        {
            var msft = await context.MsftAsync();
            var portfolio = NewPortfolio(cash: 100_000m);
            var filled = portfolio.BuyMsft(msft, 10, limit: 420m);
            filled.Accept(Now);
            portfolio.FillOrder(filled, Usd(419.1234m), Now);
            var open = portfolio.BuyMsft(msft, 5, limit: 400m);

            context.Portfolios.Add(portfolio);
            context.Orders.AddRange(filled, open);
            await context.SaveChangesAsync(Ct);
            id = portfolio.Id.Value;
        }

        await using (var context = database.CreateContext())
        {
            var loaded = await context.Portfolios.SingleAsync(p => p.Id == new Domain.Portfolios.PortfolioId(id), Ct);

            Assert.Equal(Usd(100_000m - 4_191.234m), loaded.Cash);
            Assert.Equal(Usd(2_000m), loaded.ReservedCash);
            var position = Assert.Single(loaded.Positions);
            Assert.Equal(Symbol.Of("MSFT"), position.Symbol);
            Assert.Equal(10, position.Quantity);
            Assert.Equal(Usd(419.1234m), position.AverageCost);
        }
    }

    [Fact]
    public async Task Orders_round_trip_with_optional_prices_and_status()
    {
        OrderId marketId, limitId;
        await using (var context = database.CreateContext())
        {
            var msft = await context.MsftAsync();
            var portfolio = NewPortfolio();
            var market = portfolio.BuyMsft(msft, 1, limit: null);
            var limit = portfolio.BuyMsft(msft, 2, limit: 410m);
            limit.Accept(Now);
            portfolio.FillOrder(limit, Usd(405m), Now);

            context.Portfolios.Add(portfolio);
            context.Orders.AddRange(market, limit);
            await context.SaveChangesAsync(Ct);
            (marketId, limitId) = (market.Id, limit.Id);
        }

        await using (var context = database.CreateContext())
        {
            var market = await context.Orders.SingleAsync(o => o.Id == marketId, Ct);
            var limit = await context.Orders.SingleAsync(o => o.Id == limitId, Ct);

            Assert.Equal((OrderType.Market, OrderStatus.New), (market.Type, market.Status));
            Assert.Null(market.LimitPrice);
            Assert.Null(market.FillPrice);
            Assert.Equal(Usd(420m), market.ReservedAmount);

            Assert.Equal(OrderStatus.Filled, limit.Status);
            Assert.Equal(Usd(410m), limit.LimitPrice);
            Assert.Equal(Usd(405m), limit.FillPrice);
            Assert.Equal(Quantity.Of(2), limit.Quantity);
        }
    }
}
