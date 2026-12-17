using Microsoft.Extensions.Logging;

namespace Ledgerline.Application.Pipeline;

internal static partial class Log
{
    [LoggerMessage(EventId = 1000, Level = LogLevel.Information, Message = "{Request} succeeded in {ElapsedMs} ms")]
    public static partial void Succeeded(ILogger logger, string request, long elapsedMs);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Warning, Message = "{Request} failed with {ErrorCode} in {ElapsedMs} ms")]
    public static partial void Failed(ILogger logger, string request, string errorCode, long elapsedMs);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Information, Message = "{Request} replayed for idempotency key in scope {Scope}")]
    public static partial void Replayed(ILogger logger, string request, string scope);
}
