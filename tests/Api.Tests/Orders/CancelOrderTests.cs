using System.Net;
using System.Net.Http.Json;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Orders;

namespace Ledgerline.Api.Tests.Orders;

public sealed class CancelOrderTests(ApiFactory api)
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cancelling_with_the_current_version_releases_the_cash()
    {
        var portfolioId = await api.CreatePortfolioAsync();
        var order = await PlaceAsync(portfolioId);

        var response = await CancelAsync(order.Id, order.Version);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cancelled = await response.ReadOrderAsync();
        Assert.Equal(OrderStatus.Cancelled, cancelled.Status);
        Assert.NotEqual(order.Version, cancelled.Version);
        var portfolio = await _client.GetFromJsonAsync<PortfolioDto>($"/api/v1/portfolios/{portfolioId}", ApiFactory.Json, Ct);
        Assert.Equal(0m, portfolio!.ReservedCash.Amount);
    }

    [Fact]
    public async Task Cancelling_with_a_stale_version_is_409()
    {
        var order = await PlaceAsync(await api.CreatePortfolioAsync());
        await CancelAsync(order.Id, order.Version);

        var stale = await CancelAsync(order.Id, order.Version);

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("concurrency.conflict", (await stale.ReadProblemAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Cancelling_a_cancelled_order_with_its_current_version_breaks_a_rule()
    {
        var order = await PlaceAsync(await api.CreatePortfolioAsync());
        var cancelled = await (await CancelAsync(order.Id, order.Version)).ReadOrderAsync();

        var again = await CancelAsync(order.Id, cancelled.Version);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, again.StatusCode);
        Assert.Equal(OrderErrors.InvalidTransitionCode, (await again.ReadProblemAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Listing_orders_returns_newest_first_with_versions()
    {
        var portfolioId = await api.CreatePortfolioAsync();
        var first = await PlaceAsync(portfolioId);
        var second = await PlaceAsync(portfolioId);

        var page = await _client.GetFromJsonAsync<PagedList<OrderDto>>(
            $"/api/v1/portfolios/{portfolioId}/orders?pageSize=10", ApiFactory.Json, Ct);

        Assert.Equal(2, page!.TotalCount);
        Assert.Equal([second.Id, first.Id], page.Items.Select(o => o.Id));
        Assert.All(page.Items, o => Assert.False(string.IsNullOrEmpty(o.Version)));
    }

    private async Task<OrderDto> PlaceAsync(Guid portfolioId)
    {
        var response = await _client.PlaceAsync(OrderClient.LimitBuy(portfolioId, quantity: 1), OrderClient.NewKey());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadOrderAsync();
    }

    private Task<HttpResponseMessage> CancelAsync(Guid orderId, string version) =>
        _client.PostAsync($"/api/v1/orders/{orderId}/cancel", ApiFactory.Body(new { version }), Ct);
}
