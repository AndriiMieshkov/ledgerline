using Ledgerline.Api.Http;
using Ledgerline.Application.Abstractions.Identity;
using Ledgerline.Application.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Ledgerline.Api.Auth;

/// <summary>
/// Sign-in and session endpoints. The access token goes to the client in the body and lives in
/// memory; the refresh token never reaches script: it travels only in an HttpOnly cookie scoped
/// to these endpoints. See ADR-003.
/// </summary>
internal static class AuthEndpoints
{
    public const string RefreshCookie = "ledgerline_refresh";
    public const string CookiePath = "/api/v1/auth";

    /// <summary>
    /// A custom header a cross-site form cannot send. Together with SameSite=Strict and the CORS
    /// allowlist, it stops a forged refresh or sign-out request.
    /// </summary>
    public const string CsrfHeader = "X-Ledgerline-Csrf";

    private const int MaxEmailLength = 256;
    private const int MaxPasswordLength = 128;

    public static RouteGroupBuilder MapAuth(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags("Auth").AllowAnonymous();

        auth.MapPost("/login", LoginAsync)
            .RequireRateLimiting(RateLimiting.Login)
            .WithName("Login")
            .WithSummary("Sign in. Returns an access token and sets the refresh cookie.")
            .Produces<AccessTokenResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        auth.MapPost("/refresh", RefreshAsync)
            .RequireRateLimiting(RateLimiting.Refresh)
            .WithName("Refresh")
            .WithSummary($"Rotate the refresh cookie and get a new access token. Requires the {CsrfHeader} header.")
            .Produces<AccessTokenResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        auth.MapPost("/logout", LogoutAsync)
            .RequireRateLimiting(RateLimiting.Refresh)
            .WithName("Logout")
            .WithSummary($"Revoke the session and clear the refresh cookie. Requires the {CsrfHeader} header.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return api;
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, IAuthService auth, HttpContext http, CancellationToken cancellationToken)
    {
        var fields = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > MaxEmailLength)
        {
            fields["email"] = ["Email is required."];
        }

        if (string.IsNullOrEmpty(request.Password) || request.Password.Length > MaxPasswordLength)
        {
            fields["password"] = [$"Password is required and at most {MaxPasswordLength} characters."];
        }

        if (fields.Count > 0)
        {
            return Error.Validation(fields).ToProblem();
        }

        var session = await auth.SignInAsync(request.Email.Trim(), request.Password, cancellationToken);
        return session is null ? InvalidCredentials() : Issue(http, session);
    }

    private static async Task<IResult> RefreshAsync(IAuthService auth, HttpContext http, CancellationToken cancellationToken)
    {
        if (!HasCsrfHeader(http))
        {
            return CsrfRejected();
        }

        var token = http.Request.Cookies[RefreshCookie];
        var session = token is null ? null : await auth.RefreshAsync(token, cancellationToken);
        if (session is null)
        {
            ClearCookie(http);
            return SessionExpired();
        }

        return Issue(http, session);
    }

    private static async Task<IResult> LogoutAsync(IAuthService auth, HttpContext http, CancellationToken cancellationToken)
    {
        if (!HasCsrfHeader(http))
        {
            return CsrfRejected();
        }

        if (http.Request.Cookies[RefreshCookie] is { } token)
        {
            await auth.SignOutAsync(token, cancellationToken);
        }

        ClearCookie(http);
        NoStore(http);
        return TypedResults.NoContent();
    }

    private static Ok<AccessTokenResponse> Issue(HttpContext http, AuthSession session)
    {
        http.Response.Cookies.Append(RefreshCookie, session.RefreshToken, CookieOptions(session.RefreshTokenExpiresAt));
        NoStore(http);

        var expiresIn = (int)Math.Max(0, (session.AccessTokenExpiresAt - DateTimeOffset.UtcNow).TotalSeconds);
        return TypedResults.Ok(new AccessTokenResponse(session.AccessToken, "Bearer", expiresIn, session.AccessTokenExpiresAt, session.User));
    }

    private static CookieOptions CookieOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = CookiePath,
        Expires = expires,
        IsEssential = true,
    };

    private static void ClearCookie(HttpContext http) => http.Response.Cookies.Delete(RefreshCookie, CookieOptions(null));

    private static void NoStore(HttpContext http)
    {
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers.Pragma = "no-cache";
    }

    private static bool HasCsrfHeader(HttpContext http) => !string.IsNullOrEmpty(http.Request.Headers[CsrfHeader]);

    /// <summary>One message for unknown email, wrong password and locked account: no account enumeration.</summary>
    private static ProblemHttpResult InvalidCredentials() => Problem(StatusCodes.Status401Unauthorized, "auth.invalid_credentials", "Invalid email or password.");

    private static ProblemHttpResult SessionExpired() => Problem(StatusCodes.Status401Unauthorized, "auth.session_expired", "The session has ended. Sign in again.");

    private static ProblemHttpResult CsrfRejected() => Problem(StatusCodes.Status403Forbidden, "auth.csrf_header_missing", $"The {CsrfHeader} header is required.");

    private static ProblemHttpResult Problem(int status, string code, string title) => TypedResults.Problem(new ProblemDetails
    {
        Status = status,
        Title = title,
        Extensions = { ["code"] = code },
    });
}

public sealed record LoginRequest
{
    public required string Email { get; init; }

    public required string Password { get; init; }
}

public sealed record AccessTokenResponse(
    string AccessToken, string TokenType, int ExpiresIn, DateTimeOffset ExpiresAt, AuthenticatedUser User);
