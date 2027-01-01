using System.Diagnostics;
using Ledgerline.Application;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Alerts;
using Ledgerline.Application.Common;
using Ledgerline.Application.Instruments;
using Ledgerline.Application.Orders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ledgerline.Infrastructure.Market;

/// <summary>
/// Moves prices on a timer, fills the resting limit orders and triggers the alerts the new prices
/// reach, then publishes the prices. Each step runs through the normal command pipeline in its own
/// scope and transaction, so one that fails does not hold back the prices or the other steps.
/// </summary>
internal sealed partial class PriceSimulator(
    IServiceScopeFactory scopes,
    IPriceFeed feed,
    IOptions<PriceSimulatorOptions> options,
    TimeProvider clock,
    ILogger<PriceSimulator> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        LogStarted(logger, options.Value.IntervalSeconds, options.Value.MaxMovePercent);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds), clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await TickAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    internal async Task TickAsync(CancellationToken cancellationToken)
    {
        using var activity = LedgerlineTelemetry.Source.StartActivity("PriceSimulator.Tick");
        var started = Stopwatch.GetTimestamp();
        try
        {
            var moved = await SendAsync<AdvancePricesCommand, IReadOnlyList<InstrumentDto>>(new AdvancePricesCommand(), cancellationToken);
            foreach (var orderId in await MarketableOrdersAsync(cancellationToken))
            {
                await FillAsync(orderId, cancellationToken);
            }

            await TriggerAlertsAsync(cancellationToken);

            // Last, so a client that reloads its orders or alerts on a tick already sees the changes.
            await feed.PublishAsync(
                new PriceTick(clock.GetUtcNow(), [.. moved.Value.Select(i => new PriceDto(i.Symbol, i.ReferencePrice))]), cancellationToken);
            LedgerlineTelemetry.RecordTick(succeeded: true, Stopwatch.GetElapsedTime(started));
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // For example the database is restarting. The next tick tries again.
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            LedgerlineTelemetry.RecordTick(succeeded: false, Stopwatch.GetElapsedTime(started));
            LogTickFailed(logger, exception);
        }
    }

    private async Task FillAsync(Guid orderId, CancellationToken cancellationToken)
    {
        try
        {
            await SendAsync<FillRestingOrderCommand, bool>(new FillRestingOrderCommand(orderId), cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            // The owner cancelled it or traded at the same moment. If it is still open, the next tick sees it.
            LogFillConflict(logger, orderId);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogFillFailed(logger, exception, orderId);
        }
    }

    private async Task TriggerAlertsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SendAsync<TriggerPriceAlertsCommand, int>(new TriggerPriceAlertsCommand(), cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // For example an owner deleted one of them at this moment. The next tick tries the rest again.
            LogAlertsFailed(logger, exception);
        }
    }

    private async Task<IReadOnlyList<Guid>> MarketableOrdersAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IOrderQueries>().ListMarketableAsync(cancellationToken);
    }

    private async Task<Result<TResponse>> SendAsync<TCommand, TResponse>(TCommand command, CancellationToken cancellationToken)
        where TCommand : ICommand<TResponse>
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICommandHandler<TCommand, TResponse>>().HandleAsync(command, cancellationToken);
    }

    [LoggerMessage(EventId = 2000, Level = LogLevel.Information,
        Message = "Price simulator started: a tick every {IntervalSeconds} s, moves up to {MaxMovePercent} %")]
    private static partial void LogStarted(ILogger logger, int intervalSeconds, decimal maxMovePercent);

    [LoggerMessage(EventId = 2001, Level = LogLevel.Error, Message = "Price simulator tick failed; retrying on the next tick")]
    private static partial void LogTickFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Information, Message = "Order {OrderId} changed while it was being filled")]
    private static partial void LogFillConflict(ILogger logger, Guid orderId);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Error, Message = "Filling resting order {OrderId} failed")]
    private static partial void LogFillFailed(ILogger logger, Exception exception, Guid orderId);

    [LoggerMessage(EventId = 2004, Level = LogLevel.Warning, Message = "Triggering price alerts failed; retrying on the next tick")]
    private static partial void LogAlertsFailed(ILogger logger, Exception exception);
}
