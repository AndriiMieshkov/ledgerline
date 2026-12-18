using System.Net;
using System.Net.Http.Headers;
using Ledgerline.Application.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Ledgerline.Api.Tests.Auth;

public sealed class AccessTokenTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_expired_token_is_rejected()
    {
        // Issued 30 minutes ago with a 10 minute lifetime: well past the 30 second clock skew.
        using var past = api.WithClock(new FakeTimeProvider(DateTimeOffset.UtcNow.AddMinutes(-30)));
        var (token, _) = await SessionClient.LoginAsync(SessionClient.Raw(past), await api.CreateUserAsync(Roles.Viewer));

        Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(api, token));
    }

    [Fact]
    public async Task A_tampered_token_is_rejected()
    {
        var (token, _) = await SessionClient.LoginAsync(SessionClient.Raw(api), await api.CreateUserAsync(Roles.Viewer));
        var parts = token.Split('.');
        var claims = new JsonWebToken(token).Claims.ToDictionary(c => c.Type, c => (object)c.Value);
        claims["role"] = Roles.Admin;
        var forgedPayload = System.Buffers.Text.Base64Url.EncodeToString(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(claims));

        Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(api, $"{parts[0]}.{forgedPayload}.{parts[2]}"));
    }

    [Fact]
    public async Task A_token_signed_with_an_unknown_key_is_rejected()
    {
        using var impostor = api.With(b => b.UseSetting("Jwt:SigningKeys:0:Secret", ApiFactory.NewKey()));
        var (token, _) = await SessionClient.LoginAsync(SessionClient.Raw(impostor), await api.CreateUserAsync(Roles.Viewer));

        Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(api, token));
    }

    [Fact]
    public async Task Keys_rotate_without_signing_anyone_out_and_retired_keys_stop_working()
    {
        var (oldToken, _) = await SessionClient.LoginAsync(SessionClient.Raw(api), await api.CreateUserAsync(Roles.Viewer));
        var newKey = ApiFactory.NewKey();

        // Step 1: add k2 and make it active; k1 tokens still validate.
        using var rotated = api.With(b =>
        {
            b.UseSetting("Jwt:SigningKeys:1:Id", "k2");
            b.UseSetting("Jwt:SigningKeys:1:Secret", newKey);
            b.UseSetting("Jwt:ActiveKeyId", "k2");
        });
        var (newToken, _) = await SessionClient.LoginAsync(SessionClient.Raw(rotated), await api.CreateUserAsync(Roles.Viewer));
        Assert.Equal("k1", new JsonWebToken(oldToken).Kid);
        Assert.Equal("k2", new JsonWebToken(newToken).Kid);
        Assert.Equal(HttpStatusCode.OK, await CallAsync(rotated, oldToken));
        Assert.Equal(HttpStatusCode.OK, await CallAsync(rotated, newToken));

        // Step 2: remove k1; its tokens stop working.
        using var retired = api.With(b =>
        {
            b.UseSetting("Jwt:SigningKeys:0:Id", "k2");
            b.UseSetting("Jwt:SigningKeys:0:Secret", newKey);
            b.UseSetting("Jwt:ActiveKeyId", "k2");
        });
        Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(retired, oldToken));
        Assert.Equal(HttpStatusCode.OK, await CallAsync(retired, newToken));
    }

    [Fact]
    public async Task The_token_carries_no_personal_data()
    {
        var user = await api.CreateUserAsync(Roles.Trader);
        var (token, _) = await SessionClient.LoginAsync(SessionClient.Raw(api), user);

        var jwt = new JsonWebToken(token);
        Assert.Equal(user.Id, jwt.Subject);
        Assert.DoesNotContain(jwt.Claims, c => c.Value.Contains('@', StringComparison.Ordinal));
        Assert.InRange(jwt.ValidTo - jwt.IssuedAt, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(15));
    }

    private static async Task<HttpStatusCode> CallAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> server, string token)
    {
        var client = ApiFactory.Client(server);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (await client.GetAsync("/api/v1/portfolios", Ct)).StatusCode;
    }
}
