using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ledgerline.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Api.Tests.Auth;

public sealed class LoginTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Signing_in_returns_a_short_lived_token_and_a_locked_down_refresh_cookie()
    {
        var user = await api.CreateUserAsync(Roles.Trader);

        var response = await LoginAsync(api.AnonymousClient(), user.Email, user.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Bearer", body.GetProperty("tokenType").GetString());
        Assert.InRange(body.GetProperty("expiresIn").GetInt32(), 1, 15 * 60);
        Assert.Equal([Roles.Trader], body.GetProperty("user").GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith("ledgerline_refresh=", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/v1/auth", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unknown_email_and_wrong_password_look_exactly_the_same()
    {
        var user = await api.CreateUserAsync(Roles.Viewer);
        var client = api.AnonymousClient();

        var wrongPassword = await LoginAsync(client, user.Email, "Wrong-password-123");
        var unknownEmail = await LoginAsync(client, $"nobody-{Guid.NewGuid():N}@ledgerline.test", "Wrong-password-123");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await TitleAndCodeAsync(wrongPassword), await TitleAndCodeAsync(unknownEmail));
    }

    [Fact]
    public async Task Five_failures_lock_the_account_even_against_the_right_password()
    {
        var user = await api.CreateUserAsync(Roles.Trader);
        var client = api.AnonymousClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, user.Email, "Wrong-password-123")).StatusCode);
        }

        var locked = await LoginAsync(client, user.Email, user.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Equal("auth.invalid_credentials", (await TitleAndCodeAsync(locked)).Code);
        var actions = await api.QueryAsync(db => db.AuditEntries.Where(a => a.EntityId == user.Id).Select(a => a.Action).ToListAsync(Ct));
        Assert.Contains("auth.locked_out", actions);
        Assert.Contains("auth.sign_in_locked_out", actions);
    }

    [Fact]
    public async Task Missing_fields_are_a_validation_problem()
    {
        var response = await api.AnonymousClient().PostAsJsonAsync("/api/v1/auth/login", new { email = "", password = "" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Passwords_are_never_returned_or_echoed()
    {
        var user = await api.CreateUserAsync(Roles.Viewer);

        var response = await LoginAsync(api.AnonymousClient(), user.Email, user.Password);

        Assert.DoesNotContain(user.Password, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/v1/auth/login", new { email, password }, Ct);

    private static async Task<(string? Title, string? Code)> TitleAndCodeAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return (problem.GetProperty("title").GetString(), problem.GetProperty("code").GetString());
    }
}
