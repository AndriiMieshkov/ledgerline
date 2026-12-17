using System.Diagnostics;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Common;
using Microsoft.Extensions.Logging;

namespace Ledgerline.Application.Pipeline;

/// <summary>Logs the request name, duration and outcome. Never the payload, which may hold personal data.</summary>
internal sealed class LoggingCommandDecorator<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner, ILogger<TCommand> logger) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var result = await inner.HandleAsync(command, cancellationToken);
        LoggingOutcome.Write(logger, typeof(TCommand).Name, result.Error, started);
        return result;
    }
}

internal sealed class LoggingQueryDecorator<TQuery, TResponse>(
    IQueryHandler<TQuery, TResponse> inner, ILogger<TQuery> logger) : IQueryHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var result = await inner.HandleAsync(query, cancellationToken);
        LoggingOutcome.Write(logger, typeof(TQuery).Name, result.Error, started);
        return result;
    }
}

internal static class LoggingOutcome
{
    public static void Write(ILogger logger, string request, Error? error, long started)
    {
        var elapsed = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (error is null)
        {
            Log.Succeeded(logger, request, elapsed);
        }
        else
        {
            Log.Failed(logger, request, error.Code, elapsed);
        }
    }
}
