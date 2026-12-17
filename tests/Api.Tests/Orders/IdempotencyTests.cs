using System.Net;
using Ledgerline.Domain.Portfolios;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Api.Tests.Orders;

public sealed class IdempotencyTests(ApiFactory api)
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Retrying_with_the_same_key_and_body_replays_the_first_response()
    {
        var portfolioId = await api.CreatePortfolioAsync();
        var key = OrderClient.NewKey();
        var body = OrderClient.LimitBuy(portfolioId);

        var first = await _client.PlaceAsync(body, key);
        var retry = await _client.PlaceAsync(body, key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal((await first.ReadOrderAsync()).Id, (await retry.ReadOrderAsync()).Id);
        Assert.True(retry.Headers.TryGetValues("Idempotent-Replayed", out var replayed) && replayed.Single() == "true");
        Assert.Equal(1, await CountOrdersAsync(portfolioId));
    }

    [Fact]
    public async Task Same_key_with_a_different_body_is_422()
    {
        var portfolioId = await api.CreatePortfolioAsync();
        var key = OrderClient.NewKey();
        await _client.PlaceAsync(OrderClient.LimitBuy(portfolioId, quantity: 1), key);

        var response = await _client.PlaceAsync(OrderClient.LimitBuy(portfolioId, quantity: 2), key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("idempotency.key_reused", (await response.ReadProblemAsync()).GetProperty("code").GetString());
        Assert.Equal(1, await CountOrdersAsync(portfolioId));
    }

    [Fact]
    public async Task Simultaneous_duplicates_place_exactly_one_order()
    {
        var portfolioId = await api.CreatePortfolioAsync();
        var key = OrderClient.NewKey();
        var body = OrderClient.LimitBuy(portfolioId);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => _client.PlaceAsync(body, key)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var ids = await Task.WhenAll(responses.Select(r => r.ReadOrderAsync()));
        Assert.Single(ids.Select(o => o.Id).Distinct());
        Assert.Equal(1, await CountOrdersAsync(portfolioId));
    }

    [Fact]
    public async Task A_failed_attempt_is_replayed_too_and_not_retried()
    {
        var portfolioId = await api.CreatePortfolioAsync(cash: 1_000m);
        var key = OrderClient.NewKey();
        var body = OrderClient.LimitBuy(portfolioId, quantity: 10);

        var first = await _client.PlaceAsync(body, key);
        var retry = await _client.PlaceAsync(body, key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, first.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, retry.StatusCode);
        Assert.Equal("portfolio.insufficient_cash", (await retry.ReadProblemAsync()).GetProperty("code").GetString());
    }

    private Task<int> CountOrdersAsync(Guid portfolioId) =>
        api.QueryAsync(db => db.Orders.CountAsync(o => o.PortfolioId == new PortfolioId(portfolioId), Ct));
}
