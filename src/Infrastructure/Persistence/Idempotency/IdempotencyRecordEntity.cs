namespace Ledgerline.Infrastructure.Persistence.Idempotency;

/// <summary>
/// Persistence-only row behind the Idempotent Receiver. <see cref="Id"/> is a SHA-256 of scope and
/// key, which keeps the primary key small and unique no matter how long the caller's id is.
/// </summary>
internal sealed class IdempotencyRecordEntity
{
    public required byte[] Id { get; init; }

    public required string Scope { get; init; }

    public required string Key { get; init; }

    public required string RequestHash { get; init; }

    public string? ResponseJson { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? CompletedAt { get; set; }
}
