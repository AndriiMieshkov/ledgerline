using System.Diagnostics;
using Serilog.Context;

namespace Ledgerline.Api.Http;

/// <summary>
/// Gives every request a correlation id: the caller's <c>X-Correlation-ID</c> when it is short and
/// safe, otherwise the trace id. It is echoed in the response, attached to every log line and
/// included in every problem details body, so a user's error report can be found in the logs.
/// </summary>
internal sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string Header = "X-Correlation-ID";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[Header].ToString();
        var correlationId = IsSafe(incoming)
            ? incoming
            : Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");

        context.TraceIdentifier = correlationId;
        // A caller may choose the id, so the trace needs it to be found from a user's error report.
        Activity.Current?.SetTag("ledgerline.correlation_id", correlationId);
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[Header] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }

    /// <summary>Only letters, digits and <c>-_.</c>: a caller cannot inject text into logs or headers.</summary>
    private static bool IsSafe(string value) =>
        value.Length is > 0 and <= MaxLength && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}
