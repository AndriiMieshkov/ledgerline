using Ledgerline.Application.Abstractions;

namespace Ledgerline.Api.Http;

/// <summary>The id <see cref="CorrelationIdMiddleware"/> chose for the current request.</summary>
internal sealed class HttpRequestCorrelation(IHttpContextAccessor accessor) : IRequestCorrelation
{
    public string? CorrelationId => accessor.HttpContext?.TraceIdentifier;
}
