using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Ledgerline.Infrastructure.Tests.TestData;

namespace Ledgerline.Infrastructure.Tests.Persistence;

public sealed class DomainEventDispatchTests(SqlServerFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Events_are_dispatched_after_the_changes_are_saved()
    {
        var orderVisibleAtDispatch = false;
        OrderId? orderId = null;
        var dispatcher = new RecordingDispatcher(async _ =>
        {
            // A separate connection sees the order: dispatch happens after the save, not before.
            await using var probe = database.CreateContext();
            orderVisibleAtDispatch = await probe.Orders.AnyAsync(o => o.Id == orderId, Ct);
        });

        await using var context = database.CreateContext(dispatcher);
        var portfolio = NewPortfolio();
        var order = portfolio.BuyMsft(await context.MsftAsync(), 1);
        order.Accept(Now);
        orderId = order.Id;
        context.Portfolios.Add(portfolio);
        context.Orders.Add(order);

        await context.SaveChangesAsync(Ct);

        Assert.True(orderVisibleAtDispatch);
        Assert.Collection(dispatcher.Dispatched,
            e => Assert.IsType<OrderPlaced>(e),
            e => Assert.IsType<OrderAccepted>(e));
        Assert.Empty(order.DomainEvents);
    }

    [Fact]
    public async Task Events_are_not_dispatched_when_the_save_fails()
    {
        var dispatcher = new RecordingDispatcher();
        await using var context = database.CreateContext(dispatcher);
        var portfolio = NewPortfolio();
        var order = portfolio.BuyMsft(await context.MsftAsync(), 1);
        context.Orders.Add(order); // the portfolio row is missing, so the foreign key fails

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct));

        Assert.Empty(dispatcher.Dispatched);
        Assert.NotEmpty(order.DomainEvents);
    }

    [Fact]
    public async Task Synchronous_save_is_refused_so_events_cannot_be_skipped()
    {
        await using var context = database.CreateContext();

        Assert.Throws<NotSupportedException>(() => context.SaveChanges());
    }

    [Fact]
    public async Task Dispatcher_calls_every_handler_registered_for_the_event()
    {
        var calls = new List<string>();
        var services = new ServiceCollection()
            .AddSingleton<Application.Abstractions.IDomainEventHandler<OrderAccepted>>(new Handler(calls, "first"))
            .AddSingleton<Application.Abstractions.IDomainEventHandler<OrderAccepted>>(new Handler(calls, "second"))
            .BuildServiceProvider();
        var dispatcher = new Infrastructure.Persistence.DomainEventDispatcher(services);

        IDomainEvent[] events = [new OrderAccepted(OrderId.New(), Domain.Portfolios.PortfolioId.New(), Now)];
        await dispatcher.DispatchAsync(events, Ct);

        Assert.Equal(["first", "second"], calls);
    }

    private sealed class Handler(List<string> calls, string name) : Application.Abstractions.IDomainEventHandler<OrderAccepted>
    {
        public Task HandleAsync(OrderAccepted domainEvent, CancellationToken cancellationToken)
        {
            calls.Add(name);
            return Task.CompletedTask;
        }
    }
}
