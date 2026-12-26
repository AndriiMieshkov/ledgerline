using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Identity;
using Ledgerline.Domain.Auditing;
using Ledgerline.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ledgerline.Infrastructure.Identity;

internal sealed partial class AuthService(
    UserManager<ApplicationUser> users,
    LedgerlineDbContext db,
    AccessTokenIssuer issuer,
    IOptions<JwtOptions> options,
    TimeProvider clock,
    IRequestCorrelation correlation,
    ILogger<AuthService> logger) : IAuthService
{
    private const int RefreshTokenBytes = 32;

    public async Task<AuthSession?> SignInAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            // Spend the same time as a real password check, so response timing does not reveal which emails exist.
            users.PasswordHasher.HashPassword(new ApplicationUser(), password);
            await AuditAsync("auth.sign_in_failed", "unknown", cancellationToken);
            return null;
        }

        if (await users.IsLockedOutAsync(user))
        {
            await AuditAsync("auth.sign_in_locked_out", user.Id, cancellationToken);
            return null;
        }

        if (!await users.CheckPasswordAsync(user, password))
        {
            await users.AccessFailedAsync(user);
            var lockedNow = await users.IsLockedOutAsync(user);
            await AuditAsync(lockedNow ? "auth.locked_out" : "auth.sign_in_failed", user.Id, cancellationToken);
            return null;
        }

        await users.ResetAccessFailedCountAsync(user);
        var session = await IssueSessionAsync(user, familyId: Guid.CreateVersion7(), cancellationToken);
        await AuditAsync("auth.signed_in", user.Id, cancellationToken);
        return session;
    }

    public async Task<AuthSession?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var hash = Hash(refreshToken);
        var token = await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null || token.RevokedAt is not null || token.ExpiresAt <= now)
        {
            return null;
        }

        // Claim the token atomically: of two simultaneous refreshes, exactly one consumes it.
        var consumed = token.ConsumedAt is null && await db.RefreshTokens
            .Where(t => t.Id == token.Id && t.ConsumedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.ConsumedAt, now), cancellationToken) == 1;

        if (!consumed)
        {
            var consumedAt = token.ConsumedAt ?? await db.RefreshTokens.Where(t => t.Id == token.Id)
                .Select(t => t.ConsumedAt).SingleAsync(cancellationToken);

            // Two tabs refreshing at once present the same token moments apart; that is not theft.
            if (now - consumedAt > options.Value.RefreshReuseGracePeriod)
            {
                await RevokeFamilyAsync(token.FamilyId, "reuse_detected", cancellationToken);
                LogReuseDetected(logger, token.UserId, token.FamilyId);
                await AuditAsync("auth.refresh_reuse_detected", token.UserId, cancellationToken);
                return null;
            }
        }

        var user = await users.FindByIdAsync(token.UserId);
        if (user is null || await users.IsLockedOutAsync(user))
        {
            await RevokeFamilyAsync(token.FamilyId, "user_unavailable", cancellationToken);
            return null;
        }

        return await IssueSessionAsync(user, token.FamilyId, cancellationToken);
    }

    public async Task SignOutAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var hash = Hash(refreshToken);
        var token = await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is not null)
        {
            await RevokeFamilyAsync(token.FamilyId, "signed_out", cancellationToken);
            await AuditAsync("auth.signed_out", token.UserId, cancellationToken);
        }
    }

    private async Task<AuthSession> IssueSessionAsync(ApplicationUser user, Guid familyId, CancellationToken cancellationToken)
    {
        var roles = (await users.GetRolesAsync(user)).Order(StringComparer.Ordinal).ToList();
        var (accessToken, accessExpiresAt) = issuer.Issue(user.Id, roles);

        var now = clock.GetUtcNow();
        var refreshToken = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RefreshTokenBytes));
        var refreshExpiresAt = now + options.Value.RefreshTokenLifetime;
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            FamilyId = familyId,
            TokenHash = Hash(refreshToken),
            CreatedAt = now,
            ExpiresAt = refreshExpiresAt,
        });
        await db.SaveChangesAsync(cancellationToken);

        return new AuthSession(accessToken, accessExpiresAt, refreshToken, refreshExpiresAt,
            new AuthenticatedUser(user.Id, user.Email ?? string.Empty, roles));
    }

    private async Task RevokeFamilyAsync(Guid familyId, string reason, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now).SetProperty(t => t.RevokedReason, reason), cancellationToken);
    }

    private async Task AuditAsync(string action, string userId, CancellationToken cancellationToken)
    {
        db.AuditEntries.Add(AuditEntry.Record(clock.GetUtcNow(), userId, action, "User", userId, correlation.CorrelationId));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A refresh token has 256 random bits, so a fast hash is enough; a slow password hash is not needed.</summary>
    private static byte[] Hash(string refreshToken) => SHA256.HashData(Encoding.ASCII.GetBytes(refreshToken));

    [LoggerMessage(EventId = 4001, Level = LogLevel.Warning,
        Message = "Refresh token reuse detected for user {UserId}; token family {FamilyId} revoked")]
    private static partial void LogReuseDetected(ILogger logger, string userId, Guid familyId);
}
