using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ledgerline.Api.Tests.Auth;

/// <summary>Drives the auth endpoints with explicit cookies, so a test can replay an old refresh token.</summary>
internal static class SessionClient
{
    public const string Cookie = "ledgerline_refresh";
    public const string CsrfHeader = "X-Ledgerline-Csrf";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static HttpClient Raw(WebApplicationFactory<Program> factory) => ApiFactory.Client(factory, handleCookies: false);

    public static async Task<(string AccessToken, string RefreshToken)> LoginAsync(HttpClient client, TestUser user)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = user.Password }, Ct);
        response.EnsureSuccessStatusCode();
        return (await AccessTokenAsync(response), RefreshCookie(response)!);
    }

    public static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string? refreshToken, bool csrf = true) =>
        SendAsync(client, "/api/v1/auth/refresh", refreshToken, csrf);

    public static Task<HttpResponseMessage> LogoutAsync(HttpClient client, string refreshToken) =>
        SendAsync(client, "/api/v1/auth/logout", refreshToken, csrf: true);

    public static async Task<string> AccessTokenAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!;

    /// <summary>The refresh token set by the response, or null when the cookie was cleared or absent.</summary>
    public static string? RefreshCookie(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            return null;
        }

        var value = cookies.Select(c => c.Split(';')[0]).FirstOrDefault(c => c.StartsWith(Cookie + "=", StringComparison.Ordinal))?[(Cookie.Length + 1)..];
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string? refreshToken, bool csrf)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (refreshToken is not null)
        {
            request.Headers.Add("Cookie", $"{Cookie}={refreshToken}");
        }

        if (csrf)
        {
            request.Headers.Add(CsrfHeader, "1");
        }

        return client.SendAsync(request, Ct);
    }
}
