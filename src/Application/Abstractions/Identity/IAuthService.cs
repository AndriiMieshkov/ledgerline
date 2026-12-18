namespace Ledgerline.Application.Abstractions.Identity;

/// <summary>Sign-in and session rotation. Every failure is <c>null</c>: callers cannot tell why, by design.</summary>
public interface IAuthService
{
    Task<AuthSession?> SignInAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>Exchanges a refresh token for a new session. Reusing an old token revokes the whole family.</summary>
    Task<AuthSession?> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    Task SignOutAsync(string refreshToken, CancellationToken cancellationToken);
}

public sealed record AuthSession(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    AuthenticatedUser User);

public sealed record AuthenticatedUser(string Id, string Email, IReadOnlyList<string> Roles);
