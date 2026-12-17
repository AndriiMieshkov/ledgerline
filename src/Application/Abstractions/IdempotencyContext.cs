namespace Ledgerline.Application.Abstractions;

/// <summary>Per-request flag set when a response is replayed from the idempotency store.</summary>
public sealed class IdempotencyContext
{
    public bool Replayed { get; set; }
}
