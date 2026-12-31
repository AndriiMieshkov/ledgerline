using System.Net;
using System.Net.Http.Json;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Orders;

namespace Ledgerline.Api.Tests.Orders;

public sealed class CancelOrderTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cancelling_with_the_current_version_releases_the_cash()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync();
        var order = await PlaceAsync(client, portfolioId);

        var response = await CancelAsync(client, order.Id, order.Version);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cancelled = await response.ReadOrderAsync();
        Assert.Equal(OrderStatus.Cancelled, cancelled.Status);
        Assert.NotEqual(order.Version, cancelled.Version);
        var portfolio = await client.GetFromJsonAsync<PortfolioDto>($"/api/v1/portfolios/{portfolioId}", ApiFactory.Json, Ct);
        Assert.Equal(0m, portfolio!.ReservedCash.Amount);
    }

    [Fact]
    public async Task Cancelling_with_a_stale_version_is_409()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync();
        var order = await PlaceAsync(client, portfolioId);
        await CancelAsync(client, order.Id, order.Version);

        var stale = await CancelAsync(client, order.Id, order.Version);

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("concurrency.conflict", (await stale.ReadProblemAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Cancelling_a_cancelled_order_with_its_current_version_breaks_a_rule()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync();
        var order = await PlaceAsync(client, portfolioId);
        var cancelled = await (await CancelAsync(client, order.Id, order.Version)).ReadOrderAsync();

        var again = await CancelAsync(client, order.Id, cancelled.Version);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, again.StatusCode);
        Assert.Equal(OrderErrors.InvalidTransitionCode, (await again.ReadProblemAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Listing_orders_returns_newest_first_with_versions()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync();
        var first = await PlaceAsync(client, portfolioId);
        var second = await PlaceAsync(client, portfolioId);

        var page = await client.GetFromJsonAsync<PagedList<OrderDto>>(
            $"/api/v1/portfolios/{portfolioId}/orders?pageSize=10", ApiFactory.Json, Ct);

        Assert.Equal(2, page!.TotalCount);
        Assert.Equal([second.Id, first.Id], page.Items.Select(o => o.Id));
        Assert.All(page.Items, o => Assert.False(string.IsNullOrEmpty(o.Version)));
    }

    [Fact]
    public async Task Listing_orders_filters_by_status_and_counts_every_match_across_pages()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync();
        var oldest = await PlaceAsync(client, portfolioId);
        var cancelled = await PlaceAsync(client, portfolioId);
        await PlaceAsync(client, portfolioId);
        await CancelAsync(client, cancelled.Id, cancelled.Version);

        var open = await ListAsync("status=Accepted&page=2&pageSize=1");
        var closed = await ListAsync("status=Cancelled");
        var beyond = await ListAsync("status=Accepted&page=3&pageSize=1");

        Assert.Equal([oldest.Id], open.Items.Select(o => o.Id));
        Assert.Equal((2, 2), (open.Page, open.TotalCount));
        Assert.Equal([cancelled.Id], closed.Items.Select(o => o.Id));
        Assert.Empty(beyond.Items);
        Assert.Equal(2, beyond.TotalCount);

        async Task<PagedList<OrderDto>> ListAsync(string query) => (await client.GetFromJsonAsync<PagedList<OrderDto>>(
            $"/api/v1/portfolios/{portfolioId}/orders?{query}", ApiFactory.Json, Ct))!;
    }

    private static async Task<OrderDto> PlaceAsync(HttpClient client, Guid portfolioId)
    {
        var response = await client.PlaceAsync(OrderClient.LimitBuy(portfolioId, quantity: 1), OrderClient.NewKey());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadOrderAsync();
    }

    private static Task<HttpResponseMessage> CancelAsync(HttpClient client, Guid orderId, string version) =>
        client.PostAsync($"/api/v1/orders/{orderId}/cancel", ApiFactory.Body(new { version }), Ct);
}
