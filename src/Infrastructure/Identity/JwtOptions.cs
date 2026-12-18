namespace Ledgerline.Infrastructure.Identity;

/// <summary>
/// Token settings (Options pattern). Signing keys come only from configuration (user-secrets,
/// environment variables), never from code or appsettings. Tokens are signed with
/// <see cref="ActiveKeyId"/> and validated against every listed key, so keys rotate without
/// signing anyone out: add the new key, switch the active id, remove the old key after
/// <see cref="AccessTokenLifetime"/>.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = "ledgerline";

    public string Audience { get; init; } = "ledgerline-api";

    public TimeSpan AccessTokenLifetime { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Tolerated clock difference when validating; the framework default of 5 minutes is too lax.</summary>
    public TimeSpan ClockSkew { get; init; } = TimeSpan.FromSeconds(30);

    public TimeSpan RefreshTokenLifetime { get; init; } = TimeSpan.FromDays(7);

    /// <summary>How long a just-rotated refresh token is still accepted, for two tabs refreshing at once.</summary>
    public TimeSpan RefreshReuseGracePeriod { get; init; } = TimeSpan.FromSeconds(30);

    public string ActiveKeyId { get; init; } = string.Empty;

    public IList<SigningKeyOptions> SigningKeys { get; init; } = [];
}

public sealed class SigningKeyOptions
{
    public string Id { get; init; } = string.Empty;

    /// <summary>Base64, at least 256 bits.</summary>
    public string Secret { get; init; } = string.Empty;
}
