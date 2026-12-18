using System.Net;
using System.Net.Http.Headers;
using Ledgerline.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Ledgerline.Api.Tests.Auth;

public sealed class RefreshTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Refresh_without_the_csrf_header_is_refused()
    {
        var client = SessionClient.Raw(api);
        var (_, refresh) = await SessionClient.LoginAsync(client, await api.CreateUserAsync(Roles.Viewer));

        var response = await SessionClient.RefreshAsync(client, refresh, csrf: false);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_without_a_cookie_is_401()
    {
        var response = await SessionClient.RefreshAsync(SessionClient.Raw(api), refreshToken: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_returns_a_working_access_token()
    {
        var client = SessionClient.Raw(api);
        var (_, first) = await SessionClient.LoginAsync(client, await api.CreateUserAsync(Roles.Viewer));

        var response = await SessionClient.RefreshAsync(client, first);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var second = SessionClient.RefreshCookie(response);
        Assert.NotNull(second);
        Assert.NotEqual(first, second);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await SessionClient.AccessTokenAsync(response));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/portfolios", Ct)).StatusCode);
    }

    [Fact]
    public async Task Two_tabs_refreshing_with_the_same_token_at_once_both_succeed()
    {
        var client = SessionClient.Raw(api);
        var (_, refresh) = await SessionClient.LoginAsync(client, await api.CreateUserAsync(Roles.Viewer));

        var responses = await Task.WhenAll(SessionClient.RefreshAsync(client, refresh), SessionClient.RefreshAsync(client, refresh));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    }

    [Fact]
    public async Task Reusing_a_rotated_token_after_the_grace_window_revokes_the_whole_family()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        using var server = api.WithClock(clock);
        var client = SessionClient.Raw(server);
        var user = await api.CreateUserAsync(Roles.Trader);
        var (_, stolen) = await SessionClient.LoginAsync(client, user);
        var current = SessionClient.RefreshCookie(await SessionClient.RefreshAsync(client, stolen))!;

        clock.Advance(TimeSpan.FromMinutes(1));
        var replay = await SessionClient.RefreshAsync(client, stolen);

        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SessionClient.RefreshAsync(client, current)).StatusCode);
        var actions = await api.QueryAsync(db => db.AuditEntries.Where(a => a.EntityId == user.Id).Select(a => a.Action).ToListAsync(Ct));
        Assert.Contains("auth.refresh_reuse_detected", actions);
    }

    [Fact]
    public async Task Logout_clears_the_cookie_and_revokes_the_session()
    {
        var client = SessionClient.Raw(api);
        var (_, refresh) = await SessionClient.LoginAsync(client, await api.CreateUserAsync(Roles.Viewer));

        var logout = await SessionClient.LogoutAsync(client, refresh);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Null(SessionClient.RefreshCookie(logout));
        Assert.Equal(HttpStatusCode.Unauthorized, (await SessionClient.RefreshAsync(client, refresh)).StatusCode);
    }
}
