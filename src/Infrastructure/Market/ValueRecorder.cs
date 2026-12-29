using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Portfolios;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ledgerline.Infrastructure.Market;

/// <summary>
/// Stores every portfolio's value on a timer, starting at once so a restart leaves a short gap. Apart
/// from the price simulator, because it is slower and also works with a real price feed.
/// </summary>
internal sealed partial class ValueRecorder(
    IServiceScopeFactory scopes,
    IOptions<ValueRecorderOptions> options,
    TimeProvider clock,
    ILogger<ValueRecorder> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds), clock);
        try
        {
            do
            {
                await RecordAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    internal async Task RecordAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ICommandHandler<RecordPortfolioValuesCommand, int>>()
                .HandleAsync(new RecordPortfolioValuesCommand(), cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // For example another instance stored this minute first. The chart only misses a point.
            LogRecordFailed(logger, exception);
        }
    }

    [LoggerMessage(EventId = 2100, Level = LogLevel.Warning, Message = "Storing portfolio values failed; retrying at the next interval")]
    private static partial void LogRecordFailed(ILogger logger, Exception exception);
}
