using System.Net;
using System.Text.Json;
using Ledgerline.Api.Tests.Auth;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Common;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Ledgerline.Api.Tests.Market;

/// <summary>Connects to the price hub the way a browser does: a WebSocket with the token in the URL.</summary>
internal static class PriceStreamClient
{
    public const string Path = "/hubs/prices";

    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public static HubConnection Create(WebApplicationFactory<Program> server, string? token) =>
        new HubConnectionBuilder().WithUrl($"https://localhost{Path}", options =>
        {
            options.SkipNegotiation = true;
            options.Transports = HttpTransportType.WebSockets;
            options.WebSocketFactory = async (_, ct) => await server.Server.CreateWebSocketClient()
                .ConnectAsync(new Uri($"https://localhost{Path}{(token is null ? "" : $"?access_token={token}")}"), ct);
        }).Build();

    /// <summary>
    /// Connects and waits until broadcasts arrive. The client is "started" once the handshake is
    /// answered, but the server adds it to the audience just after that, so a message sent straight
    /// away can miss it. Empty ticks probe for that moment; <see cref="NextTickAsync"/> ignores them.
    /// </summary>
    public static async Task StartReceivingAsync(this HubConnection connection, WebApplicationFactory<Program> server)
    {
        var ct = TestContext.Current.CancellationToken;
        var receiving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var probe = connection.On<JsonElement>("PricesChanged", _ => receiving.TrySetResult());
        await connection.StartAsync(ct);

        var feed = server.Services.GetRequiredService<IPriceFeed>();
        for (var waited = TimeSpan.Zero; !receiving.Task.IsCompleted; waited += TimeSpan.FromMilliseconds(50))
        {
            Assert.True(waited < Timeout, "The connection never received a broadcast.");
            await feed.PublishAsync(new PriceTick(DateTimeOffset.UnixEpoch, []), ct);
            await Task.WhenAny(receiving.Task, Task.Delay(50, ct));
        }
    }

    /// <summary>The next tick that carries prices. Call it before publishing.</summary>
    public static Task<JsonElement> NextTickAsync(this HubConnection connection)
    {
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>("PricesChanged", tick =>
        {
            if (tick.GetProperty("prices").GetArrayLength() > 0)
            {
                received.TrySetResult(tick);
            }
        });
        return received.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
    }
}

public sealed class PriceStreamTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Roles.Viewer)]
    [InlineData(Roles.Trader)]
    [InlineData(Roles.Admin)]
    public async Task Every_role_receives_published_prices(string role)
    {
        await using var connection = PriceStreamClient.Create(api, await TokenAsync(role));
        await connection.StartReceivingAsync(api);
        var next = connection.NextTickAsync();

        var at = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
        await PublishAsync(api, new PriceTick(at, [new PriceDto("MSFT", new MoneyDto(421.5m, "USD"))]));

        // The exact JSON is the contract with the web client.
        Assert.Equal(
            """{"at":"2026-12-23T10:00:00+00:00","prices":[{"symbol":"MSFT","price":{"amount":421.5,"currency":"USD"}}]}""",
            (await next).GetRawText());
    }

    [Fact]
    public async Task Anonymous_and_forged_connections_are_refused()
    {
        var token = await TokenAsync(Roles.Viewer);

        await AssertRefusedAsync(api, token: null, HttpStatusCode.Unauthorized);
        await AssertRefusedAsync(api, token[..^4] + "AAAA", HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("/api/v1/portfolios")]
    [InlineData("/api/v1/instruments")]
    [InlineData("/hubs/pricesx")]
    public async Task A_token_in_the_url_is_accepted_only_by_the_hub(string path)
    {
        var token = await TokenAsync(Roles.Viewer);

        var response = await api.AnonymousClient().GetAsync($"{path}?access_token={token}", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_connection_closes_when_its_token_expires()
    {
        // Issued almost ten minutes ago, so it expires in about five seconds.
        using var past = api.WithClock(new FakeTimeProvider(DateTimeOffset.UtcNow.AddMinutes(-10).AddSeconds(5)));
        var (token, _) = await SessionClient.LoginAsync(SessionClient.Raw(past), await api.CreateUserAsync(Roles.Viewer));
        await using var connection = PriceStreamClient.Create(api, token);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };

        await connection.StartAsync(Ct);

        await closed.Task.WaitAsync(PriceStreamClient.Timeout, Ct);
    }

    [Fact]
    public async Task Open_connections_are_capped_per_user_and_freed_on_disconnect()
    {
        await using var server = api.With(b => b.UseSetting("RateLimits:OpenStreams", "1"));
        var token = await TokenAsync(Roles.Viewer);
        var first = PriceStreamClient.Create(server, token);
        await first.StartAsync(Ct);

        await AssertRefusedAsync(server, token, HttpStatusCode.TooManyRequests);
        await using var otherUser = PriceStreamClient.Create(server, await TokenAsync(Roles.Viewer));
        await otherUser.StartAsync(Ct);

        await first.DisposeAsync();
        await ConnectEventuallyAsync(server, token);
    }

    private static async Task ConnectEventuallyAsync(WebApplicationFactory<Program> server, string token)
    {
        // The server notices the disconnect a moment after the client.
        for (var attempt = 0; ; attempt++)
        {
            await using var connection = PriceStreamClient.Create(server, token);
            try
            {
                await connection.StartAsync(Ct);
                return;
            }
            catch (InvalidOperationException) when (attempt < 50)
            {
                await Task.Delay(100, Ct);
            }
        }
    }

    private static async Task AssertRefusedAsync(WebApplicationFactory<Program> server, string? token, HttpStatusCode expected)
    {
        await using var connection = PriceStreamClient.Create(server, token);

        // The in-memory WebSocket client reports a refused handshake with its status code.
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => connection.StartAsync(Ct));

        Assert.Contains($"{(int)expected}", exception.Message, StringComparison.Ordinal);
    }

    private async Task<string> TokenAsync(string role) =>
        await ApiFactory.SignInAsync(api.AnonymousClient(), await api.CreateUserAsync(role));

    private static Task PublishAsync(WebApplicationFactory<Program> server, PriceTick tick) =>
        server.Services.GetRequiredService<IPriceFeed>().PublishAsync(tick, Ct);
}
