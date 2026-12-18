using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Ledgerline.Api.Tests.Platform;

public sealed class HardeningTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Too_many_sign_in_attempts_are_429_with_retry_after()
    {
        using var limited = api.With(b =>
        {
            b.UseSetting("RateLimits:Login:PermitLimit", "2");
            b.UseSetting("RateLimits:Login:WindowSeconds", "60");
        });
        var client = ApiFactory.Client(limited);

        HttpResponseMessage last = null!;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            last = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "x@ledgerline.test", password = "Wrong-password-123" }, Ct);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last.StatusCode);
        Assert.NotNull(last.Headers.RetryAfter);
        Assert.Equal("rate_limited", (await last.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var response = await api.AnonymousClient().GetAsync("/health/live", Ct);

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("default-src 'none'", csp, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", csp, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cors_allows_only_the_configured_origin()
    {
        var client = api.AnonymousClient();

        var allowed = await client.SendAsync(Preflight(ApiFactory.AllowedOrigin), Ct);
        var evil = await client.SendAsync(Preflight("https://evil.example"), Ct);

        Assert.Equal(ApiFactory.AllowedOrigin, allowed.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("true", allowed.Headers.GetValues("Access-Control-Allow-Credentials").Single());
        Assert.False(evil.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static HttpRequestMessage Preflight(string origin) => new(HttpMethod.Options, "/api/v1/portfolios")
    {
        Headers =
        {
            { "Origin", origin },
            { "Access-Control-Request-Method", "GET" },
            { "Access-Control-Request-Headers", "authorization" },
        },
    };
}
