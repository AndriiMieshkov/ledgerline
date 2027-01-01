using System.Diagnostics;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Common;
using Microsoft.Extensions.Logging;

namespace Ledgerline.Application.Pipeline;

/// <summary>
/// Logs the request name, duration and outcome, and records them as a span and a metric.
/// Never the payload, which may hold personal data.
/// </summary>
internal sealed class LoggingCommandDecorator<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner, ILogger<TCommand> logger) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken) =>
        ObservedRequest.RunAsync(logger, typeof(TCommand).Name, () => inner.HandleAsync(command, cancellationToken));
}

internal sealed class LoggingQueryDecorator<TQuery, TResponse>(
    IQueryHandler<TQuery, TResponse> inner, ILogger<TQuery> logger) : IQueryHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    public Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken) =>
        ObservedRequest.RunAsync(logger, typeof(TQuery).Name, () => inner.HandleAsync(query, cancellationToken));
}

internal static class ObservedRequest
{
    public static async Task<Result<TResponse>> RunAsync<TResponse>(ILogger logger, string request, Func<Task<Result<TResponse>>> handle)
    {
        using var activity = LedgerlineTelemetry.Source.StartActivity(request);
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = await handle();
            var elapsed = Stopwatch.GetElapsedTime(started);
            if (result.Error is { } error)
            {
                // A refused request is a normal outcome, so the span is tagged but not marked as failed.
                activity?.SetTag("ledgerline.outcome", error.Code);
                LedgerlineTelemetry.RecordRequest(request, error.Code, elapsed);
                Log.Failed(logger, request, error.Code, (long)elapsed.TotalMilliseconds);
            }
            else
            {
                activity?.SetTag("ledgerline.outcome", "ok");
                LedgerlineTelemetry.RecordRequest(request, "ok", elapsed);
                Log.Succeeded(logger, request, (long)elapsed.TotalMilliseconds);
            }

            return result;
        }
        catch (Exception exception)
        {
            // Only the type: a message can quote data. The exception itself is logged where it is handled.
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            LedgerlineTelemetry.RecordRequest(request, "exception", Stopwatch.GetElapsedTime(started));
            throw;
        }
    }
}
