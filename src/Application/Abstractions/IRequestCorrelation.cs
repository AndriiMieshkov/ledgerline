namespace Ledgerline.Application.Abstractions;

/// <summary>
/// Links what a request stores to its log lines and error responses. Null in background work,
/// which has no request.
/// </summary>
public interface IRequestCorrelation
{
    string? CorrelationId { get; }
}
