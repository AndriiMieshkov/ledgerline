using System.Collections.Concurrent;
using System.Diagnostics;
using Ledgerline.Application;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Orders;
using Ledgerline.Domain.Alerts;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Infrastructure.Market;
using Ledgerline.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

namespace Ledgerline.Api.Tests.Market;

/// <summary>One database for this class: ticks move every price, which would disturb the shared one.</summary>
public sealed class MarketDatabase(ApiFactory api) : IAsyncLifetime
{
    public ApiFactory Api => api;

    public string ConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync() => ConnectionString = await api.CreateDatabaseAsync("LedgerlineMarket");

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>Ticks of up to 10%. Prices carry over between tests, so each works from the current one.</summary>
public sealed class PriceSimulatorTests(MarketDatabase market) : IClassFixture<MarketDatabase>
{
    private const double Falls = 0.0;
    private const double Unchanged = 0.5;
    private const double Rises = 1.0;

    private static readonly Symbol Msft = Symbol.Of("MSFT");
    private static readonly Symbol Jpm = Symbol.Of("JPM");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_tick_moves_and_stores_every_price()
    {
        await using var server = Server(Falls);
        var before = await PricesAsync(server);

        await TickAsync(server);

        var after = await PricesAsync(server);
        Assert.Equal(8, after.Count);
        Assert.All(after, price => Assert.Equal(before[price.Key].Multiply(0.9m), price.Value));
    }

    [Fact]
    public async Task A_tick_is_one_trace_with_a_span_for_every_step()
    {
        await using var server = Server(Unchanged);
        var spans = new ConcurrentQueue<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == LedgerlineTelemetry.Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = spans.Enqueue,
        };
        ActivitySource.AddActivityListener(listener);
        using var parent = new Activity("test").Start();

        await TickAsync(server);

        var trace = spans.Where(s => s.TraceId == parent.TraceId).ToList();
        var tick = Assert.Single(trace, s => s.OperationName == "PriceSimulator.Tick");
        foreach (var step in new[] { "AdvancePricesCommand", "TriggerPriceAlertsCommand" })
        {
            Assert.Equal(tick.SpanId, Assert.Single(trace, s => s.OperationName == step).ParentSpanId);
        }
    }

    [Fact]
    public async Task A_resting_buy_fills_at_the_new_price_when_it_falls_to_the_limit()
    {
        await using var server = Server(Falls);
        var price = (await PricesAsync(server))[Msft];
        var order = await PlaceAsync(server, Msft, OrderSide.Buy, limit: price.Multiply(0.95m));

        await TickAsync(server);

        var newPrice = price.Multiply(0.9m);
        var (filled, portfolio) = await LoadAsync(server, order);
        Assert.Equal((OrderStatus.Filled, newPrice), (filled.Status, filled.FillPrice));
        Assert.Equal(Usd(100_000m) - newPrice.Multiply(10), portfolio.Cash);
        Assert.Equal(Usd(0m), portfolio.ReservedCash);
        Assert.Equal(10, Assert.Single(portfolio.Positions).Quantity);
    }

    [Fact]
    public async Task A_resting_sell_fills_when_the_price_rises_to_the_limit()
    {
        await using var server = Server(Rises);
        var price = (await PricesAsync(server))[Msft];
        var order = await PlaceAsync(server, Msft, OrderSide.Sell, limit: price.Multiply(1.05m), holding: true);

        await TickAsync(server);

        var (filled, portfolio) = await LoadAsync(server, order);
        Assert.Equal((OrderStatus.Filled, price.Multiply(1.1m)), (filled.Status, filled.FillPrice));
        Assert.Empty(portfolio.Positions);
    }

    [Fact]
    public async Task An_order_the_price_has_not_reached_stays_open()
    {
        await using var server = Server(Falls);
        var price = (await PricesAsync(server))[Msft];
        var order = await PlaceAsync(server, Msft, OrderSide.Buy, limit: price.Multiply(0.5m));

        await TickAsync(server);

        var (open, portfolio) = await LoadAsync(server, order);
        Assert.Equal(OrderStatus.Accepted, open.Status);
        Assert.Equal(price.Multiply(0.5m).Multiply(10), portfolio.ReservedCash);
    }

    [Fact]
    public async Task A_fill_by_the_simulator_is_audited_once_as_the_system()
    {
        await using var server = Server(Falls);
        var price = (await PricesAsync(server))[Msft];
        var order = await PlaceAsync(server, Msft, OrderSide.Buy, limit: price.Multiply(0.95m));

        await TickAsync(server);
        await TickAsync(server);

        var entityId = order.ToString();
        var entries = await QueryAsync(server, db => db.AuditEntries.AsNoTracking()
            .Where(e => e.EntityId == entityId && e.Action == "order.filled").ToListAsync(Ct));
        var entry = Assert.Single(entries);
        Assert.Equal(ICurrentUser.System, entry.Actor);
        Assert.Null(entry.CorrelationId);
    }

    [Fact]
    public async Task An_order_that_cannot_fill_does_not_hold_back_the_others()
    {
        await using var server = Server(Rises);
        var prices = await PricesAsync(server);
        var broken = await PlaceAsync(server, Msft, OrderSide.Sell, prices[Msft].Multiply(1.05m), holding: true);
        var healthy = await PlaceAsync(server, Jpm, OrderSide.Sell, prices[Jpm].Multiply(1.05m), holding: true);
        var brokenPortfolio = (await LoadAsync(server, broken)).Portfolio.Id;
        await QueryAsync(server, db => db.Database.ExecuteSqlAsync($"DELETE FROM Positions WHERE PortfolioId = {brokenPortfolio.Value}", Ct));

        await TickAsync(server);

        Assert.Equal(OrderStatus.Accepted, (await LoadAsync(server, broken)).Order.Status);
        Assert.Equal(OrderStatus.Filled, (await LoadAsync(server, healthy)).Order.Status);
    }

    [Fact]
    public async Task An_order_cancelled_after_it_was_listed_is_left_alone()
    {
        await using var server = Server(Unchanged);
        var price = (await PricesAsync(server))[Msft];
        var order = await PlaceAsync(server, Msft, OrderSide.Buy, limit: price.Multiply(0.95m));
        await QueryAsync(server, async db =>
        {
            var tracked = await db.Orders.SingleAsync(o => o.Id == order, Ct);
            var portfolio = await db.Portfolios.SingleAsync(p => p.Id == tracked.PortfolioId, Ct);
            portfolio.CancelOrder(tracked, DateTimeOffset.UtcNow);
            return await db.SaveChangesAsync(Ct);
        });

        await using var scope = server.Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<FillRestingOrderCommand, bool>>();
        var result = await handler.HandleAsync(new FillRestingOrderCommand(order.Value), Ct);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value);
        Assert.Equal(OrderStatus.Cancelled, (await LoadAsync(server, order)).Order.Status);
    }

    [Fact]
    public async Task A_tick_triggers_exactly_the_alerts_the_new_price_reaches()
    {
        await using var server = Server(Falls);
        var price = (await PricesAsync(server))[Msft];
        var reached = await AlertAsync(server, AlertDirection.Below, price.Multiply(0.95m));
        var tooLow = await AlertAsync(server, AlertDirection.Below, price.Multiply(0.5m));
        var otherWay = await AlertAsync(server, AlertDirection.Above, price.Multiply(1.05m));

        await TickAsync(server);

        var alert = await AlertAsync(server, reached);
        Assert.Equal(price.Multiply(0.9m), alert.TriggeredPrice);
        Assert.True((await AlertAsync(server, tooLow)).IsActive);
        Assert.True((await AlertAsync(server, otherWay)).IsActive);
    }

    [Fact]
    public async Task An_alert_triggers_once_even_if_the_price_keeps_going()
    {
        await using var server = Server(Rises);
        var price = (await PricesAsync(server))[Msft];
        var id = await AlertAsync(server, AlertDirection.Above, price.Multiply(1.05m));
        await TickAsync(server);
        var first = await AlertAsync(server, id);

        await TickAsync(server);

        var second = await AlertAsync(server, id);
        Assert.NotNull(first.TriggeredAt);
        Assert.Equal((first.TriggeredAt, first.TriggeredPrice), (second.TriggeredAt, second.TriggeredPrice));
    }

    [Fact]
    public async Task An_alert_is_stored_as_triggered_before_the_price_is_published()
    {
        await using var server = Server(Falls);
        var price = (await PricesAsync(server))[Msft];
        var id = await AlertAsync(server, AlertDirection.Below, price.Multiply(0.95m));
        bool? activeWhenPublished = null;
        var feed = new CallbackFeed(async () => activeWhenPublished = (await AlertAsync(server, id)).IsActive);
        await using var observed = server.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IPriceFeed>(feed)));

        await TickAsync(observed);

        Assert.False(activeWhenPublished);
    }

    [Fact]
    public async Task A_tick_streams_the_stored_prices_to_connected_clients()
    {
        await using var server = Server(Rises);
        var token = await ApiFactory.SignInAsync(market.Api.AnonymousClient(), await market.Api.CreateUserAsync(Roles.Viewer));
        await using var connection = PriceStreamClient.Create(server, token);
        await connection.StartReceivingAsync(server);
        var next = connection.NextTickAsync();

        await TickAsync(server);

        var streamed = (await next).GetProperty("prices").EnumerateArray().ToDictionary(
            p => Symbol.Of(p.GetProperty("symbol").GetString()!), p => Usd(p.GetProperty("price").GetProperty("amount").GetDecimal()));
        Assert.Equal(await PricesAsync(server), streamed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_timer_ticks_only_when_the_simulator_is_enabled(bool enabled)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var server = Server(Falls, enabled, clock);
        var before = (await PricesAsync(server))[Msft];

        // The service creates its timer on a background thread, so keep advancing until it has ticked.
        var moved = false;
        for (var i = 0; i < (enabled ? 100 : 10) && !moved; i++)
        {
            clock.Advance(TimeSpan.FromSeconds(2));
            await Task.Delay(50, Ct);
            moved = (await PricesAsync(server))[Msft] < before;
        }

        Assert.Equal(enabled, moved);
    }

    private WebApplicationFactory<Program> Server(double sample, bool enabled = false, TimeProvider? clock = null) =>
        market.Api.With(builder =>
        {
            builder.UseSetting("Database:ConnectionString", market.ConnectionString);
            builder.UseSetting("PriceSimulator:Enabled", enabled ? "true" : "false");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(new PriceWalk(0.1m, new FixedRandom(sample)));
                services.AddSingleton(clock ?? TimeProvider.System);
            });
        });

    private static Task TickAsync(WebApplicationFactory<Program> server) =>
        server.Services.GetServices<IHostedService>().OfType<PriceSimulator>().Single().TickAsync(Ct);

    private static Task<Dictionary<Symbol, Money>> PricesAsync(WebApplicationFactory<Program> server) =>
        QueryAsync(server, async db => (await db.Instruments.AsNoTracking().ToListAsync(Ct)).ToDictionary(i => i.Symbol, i => i.ReferencePrice));

    /// <summary>An open limit order for 10 shares in a new portfolio, which first buys them when <paramref name="holding"/>.</summary>
    private static Task<OrderId> PlaceAsync(
        WebApplicationFactory<Program> server, Symbol symbol, OrderSide side, Money limit, bool holding = false) =>
        QueryAsync(server, async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var instrument = await db.Instruments.SingleAsync(i => i.Id == symbol, Ct);
            var portfolio = Portfolio.Open($"market-{Guid.NewGuid():N}", "Test", Usd(100_000m), Usd(50_000m), now);
            db.Portfolios.Add(portfolio);
            if (holding)
            {
                var opening = portfolio.PlaceOrder(instrument, OrderSide.Buy, OrderType.Market, Quantity.Of(10), null, now);
                opening.Accept(now);
                Assert.True(PaperExecution.TryFill(portfolio, opening, instrument, now));
                db.Orders.Add(opening);
            }

            var order = portfolio.PlaceOrder(instrument, side, OrderType.Limit, Quantity.Of(10), limit, now);
            order.Accept(now);
            db.Orders.Add(order);
            await db.SaveChangesAsync(Ct);
            return order.Id;
        });

    private static Task<PriceAlertId> AlertAsync(WebApplicationFactory<Program> server, AlertDirection direction, Money target) =>
        QueryAsync(server, async db =>
        {
            var msft = await db.Instruments.SingleAsync(i => i.Id == Msft, Ct);
            var alert = PriceAlert.Create($"market-{Guid.NewGuid():N}", msft, direction, target.Amount, DateTimeOffset.UtcNow);
            db.PriceAlerts.Add(alert);
            await db.SaveChangesAsync(Ct);
            return alert.Id;
        });

    private static Task<PriceAlert> AlertAsync(WebApplicationFactory<Program> server, PriceAlertId id) =>
        QueryAsync(server, db => db.PriceAlerts.AsNoTracking().SingleAsync(a => a.Id == id, Ct));

    private static Task<(Order Order, Portfolio Portfolio)> LoadAsync(WebApplicationFactory<Program> server, OrderId id) =>
        QueryAsync(server, async db =>
        {
            var order = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == id, Ct);
            return (order, await db.Portfolios.AsNoTracking().SingleAsync(p => p.Id == order.PortfolioId, Ct));
        });

    private static async Task<T> QueryAsync<T>(WebApplicationFactory<Program> server, Func<LedgerlineDbContext, Task<T>> query)
    {
        await using var scope = server.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<LedgerlineDbContext>());
    }

    private static Money Usd(decimal amount) => Money.Of(amount, Currency.Usd);

    private sealed class CallbackFeed(Func<Task> published) : IPriceFeed
    {
        public Task PublishAsync(PriceTick tick, CancellationToken cancellationToken) => published();
    }

    private sealed class FixedRandom(double sample) : Random
    {
        public override double NextDouble() => sample;
    }
}
