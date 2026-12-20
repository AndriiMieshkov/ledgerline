using System.Net.Http.Json;
using System.Text.Json;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Common;

namespace Ledgerline.Api.Tests.Orders;

internal static class OrderClient
{
    /// <summary>MSFT's reference price in the seed data; a buy limit below it rests as an open order.</summary>
    public const decimal MsftReference = 420m;

    /// <summary>Defaults to a resting buy (limit below the reference) so the order stays open.</summary>
    public static object LimitBuy(Guid portfolioId, int quantity = 10, decimal limit = 400m) => new
    {
        portfolioId,
        symbol = "MSFT",
        side = "Buy",
        type = "Limit",
        quantity,
        limitPrice = limit,
    };

    public static object MarketOrder(Guid portfolioId, string side, int quantity, string symbol = "MSFT") => new
    {
        portfolioId,
        symbol,
        side,
        type = "Market",
        quantity,
    };

    public static Task<HttpResponseMessage> PlaceAsync(this HttpClient client, object body, string? idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders") { Content = ApiFactory.Body(body) };
        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static async Task<OrderDto> ReadOrderAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<OrderDto>(ApiFactory.Json, TestContext.Current.CancellationToken))!;

    public static async Task<JsonElement> ReadProblemAsync(this HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    public static string NewKey() => $"test-{Guid.NewGuid():N}";

    /// <summary>A signed-in trader and a portfolio they own.</summary>
    public static async Task<(HttpClient Client, Guid PortfolioId)> TraderWithPortfolioAsync(this ApiFactory api, decimal cash = 100_000m)
    {
        var (client, user) = await api.SignedInAsync(Roles.Trader);
        return (client, await api.CreatePortfolioAsync(user.Id, cash));
    }
}
