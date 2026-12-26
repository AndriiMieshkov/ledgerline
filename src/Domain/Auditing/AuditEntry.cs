namespace Ledgerline.Domain.Auditing;

/// <summary>
/// An append-only record of who did what to which entity, and when. It has no way to change after
/// creation; persistence refuses updates and deletes as a second line of defence.
/// <see cref="Details"/> is a small JSON summary and must never contain secrets or personal data.
/// </summary>
public sealed class AuditEntry
{
    public const int MaxActorLength = 450;
    public const int MaxActionLength = 64;
    public const int MaxEntityTypeLength = 64;
    public const int MaxEntityIdLength = 64;
    public const int MaxCorrelationIdLength = 64;
    public const int MaxDetailsLength = 4000;

    private AuditEntry(
        Guid id, DateTimeOffset occurredAt, string actor, string action, string entityType, string entityId, string? correlationId, string? details)
    {
        Id = id;
        OccurredAt = occurredAt;
        Actor = actor;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        CorrelationId = correlationId;
        Details = details;
    }

    public Guid Id { get; }

    public DateTimeOffset OccurredAt { get; }

    /// <summary>The user id, or <c>system</c> for background work.</summary>
    public string Actor { get; }

    /// <summary>A stable action code such as <c>order.placed</c>.</summary>
    public string Action { get; }

    public string EntityType { get; }

    public string EntityId { get; }

    /// <summary>The request that caused this, as in its log lines. Null for background work and rows older than the column.</summary>
    public string? CorrelationId { get; }

    public string? Details { get; }

    public static AuditEntry Record(
        DateTimeOffset occurredAt, string actor, string action, string entityType, string entityId, string? correlationId, string? details = null)
    {
        Require(actor, MaxActorLength);
        Require(action, MaxActionLength);
        Require(entityType, MaxEntityTypeLength);
        Require(entityId, MaxEntityIdLength);
        if (correlationId is not null)
        {
            Require(correlationId, MaxCorrelationIdLength);
        }

        if (details is not null)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(details.Length, MaxDetailsLength, nameof(details));
        }

        return new AuditEntry(Guid.CreateVersion7(), occurredAt, actor, action, entityType, entityId, correlationId, details);
    }

    private static void Require(string value, int maxLength, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? name = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value.Length, maxLength, name);
    }
}
