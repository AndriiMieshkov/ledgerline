namespace Ledgerline.Infrastructure.Identity;

/// <summary>
/// One refresh token. Only a SHA-256 hash of the token is stored, so a database leak does not leak
/// usable tokens. Every rotation creates a new token in the same family; presenting a consumed
/// token outside the grace window revokes the whole family.
/// </summary>
internal sealed class RefreshToken
{
    public Guid Id { get; init; }

    public required string UserId { get; init; }

    /// <summary>All tokens descended from one sign-in.</summary>
    public Guid FamilyId { get; init; }

    public required byte[] TokenHash { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }

    /// <summary>When the token was exchanged for a new one; a token can be exchanged once.</summary>
    public DateTimeOffset? ConsumedAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public string? RevokedReason { get; set; }
}
