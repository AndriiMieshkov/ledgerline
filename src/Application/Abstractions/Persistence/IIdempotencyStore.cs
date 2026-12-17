namespace Ledgerline.Application.Abstractions.Persistence;

/// <summary>Idempotent Receiver storage: one row per (scope, key) with the request hash and the stored outcome.</summary>
public interface IIdempotencyStore
{
    /// <summary>
    /// Claims the key inside the current transaction. Returns <c>null</c> when the key is new; otherwise
    /// the record that already owns it. A concurrent duplicate waits on the key's lock until the first
    /// request commits, then sees its record.
    /// </summary>
    Task<IdempotencyRecord?> TryClaimAsync(string scope, string key, string requestHash, CancellationToken cancellationToken);

    /// <summary>Stores the outcome for the claimed key; saved with the rest of the unit of work.</summary>
    Task CompleteAsync(string scope, string key, string responseJson, CancellationToken cancellationToken);
}

public sealed record IdempotencyRecord(string RequestHash, string? ResponseJson);
