using Ledgerline.Api.Auth;
using Ledgerline.Api.Http;
using Ledgerline.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;

namespace Ledgerline.Api.Hubs;

/// <summary>The messages the server sends to connected clients.</summary>
public interface IPriceClient
{
    Task PricesChanged(PriceTick tick);
}

/// <summary>
/// Streams prices to every signed-in user. One way: it has no methods for clients to call, and
/// everyone gets the same public prices, so there is nothing to authorize per message.
/// </summary>
[Authorize(Policy = Policies.ReadPortfolios)]
internal sealed class PriceHub : Hub<IPriceClient>
{
    public const string Path = "/hubs/prices";
}

internal sealed class SignalRPriceFeed(IHubContext<PriceHub, IPriceClient> hub) : IPriceFeed
{
    public Task PublishAsync(PriceTick tick, CancellationToken cancellationToken) => hub.Clients.All.PricesChanged(tick);
}

internal static class HubSetup
{
    /// <summary>Clients send only the handshake and keep-alive pings.</summary>
    private const int MaxClientMessageBytes = 1024;

    public static IServiceCollection AddHubs(this IServiceCollection services)
    {
        services.AddSignalR(options => options.MaximumReceiveMessageSize = MaxClientMessageBytes);
        services.AddSingleton<IPriceFeed, SignalRPriceFeed>();
        return services;
    }

    public static IEndpointRouteBuilder MapHubs(this IEndpointRouteBuilder app)
    {
        app.MapHub<PriceHub>(PriceHub.Path, options =>
        {
            // One long-lived request per client, so the connection limit counts connections.
            options.Transports = HttpTransportType.WebSockets;
            // A connection must not outlive its access token; the client reconnects with a fresh one.
            options.CloseOnAuthenticationExpiration = true;
        }).RequireRateLimiting(RateLimiting.Streams);
        return app;
    }
}
