using System.Net;
using System.Net.Http.Json;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Api.Tests.Orders;

public sealed class PlaceOrderTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_resting_limit_order_returns_201_reserves_cash_and_audits_the_change()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync(cash: 100_000m);

        var response = await client.PlaceAsync(OrderClient.LimitBuy(portfolioId, quantity: 10, limit: 400m), OrderClient.NewKey());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await response.ReadOrderAsync();
        Assert.Equal($"/api/v1/orders/{order.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal((OrderStatus.Accepted, "MSFT", 10), (order.Status, order.Symbol, order.Quantity));
        Assert.False(string.IsNullOrEmpty(order.Version));

        var portfolio = await client.GetFromJsonAsync<PortfolioDto>($"/api/v1/portfolios/{portfolioId}", ApiFactory.Json, Ct);
        Assert.Equal(4_000m, portfolio!.ReservedCash.Amount);
        Assert.Equal(96_000m, portfolio.AvailableCash.Amount);
        Assert.Empty(portfolio.Positions);

        var actions = await api.QueryAsync(db => db.AuditEntries
            .Where(a => a.EntityId == order.Id.ToString()).OrderBy(a => a.Action).Select(a => a.Action).ToListAsync(Ct));
        Assert.Equal(["order.accepted", "order.placed"], actions);
    }

    [Fact]
    public async Task A_market_buy_fills_at_the_reference_price_and_opens_a_position()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync(cash: 100_000m);

        var response = await client.PlaceAsync(OrderClient.MarketOrder(portfolioId, "Buy", 10), OrderClient.NewKey());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await response.ReadOrderAsync();
        Assert.Equal(OrderStatus.Filled, order.Status);
        Assert.Equal(OrderClient.MsftReference, order.FillPrice?.Amount);

        var portfolio = await client.GetFromJsonAsync<PortfolioDto>($"/api/v1/portfolios/{portfolioId}", ApiFactory.Json, Ct);
        Assert.Equal((95_800m, 0m), (portfolio!.Cash.Amount, portfolio.ReservedCash.Amount));
        var position = Assert.Single(portfolio.Positions);
        Assert.Equal(("MSFT", 10, OrderClient.MsftReference), (position.Symbol, position.Quantity, position.AverageCost.Amount));
        Assert.Equal(OrderClient.MsftReference, position.MarketPrice.Amount);

        var actions = await api.QueryAsync(db => db.AuditEntries
            .Where(a => a.EntityId == order.Id.ToString()).OrderBy(a => a.Action).Select(a => a.Action).ToListAsync(Ct));
        Assert.Equal(["order.accepted", "order.filled", "order.placed"], actions);
    }

    [Fact]
    public async Task A_marketable_limit_fills_at_the_better_reference_price()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync(cash: 100_000m);

        var response = await client.PlaceAsync(OrderClient.LimitBuy(portfolioId, quantity: 10, limit: 450m), OrderClient.NewKey());

        var order = await response.ReadOrderAsync();
        Assert.Equal((OrderStatus.Filled, OrderClient.MsftReference), (order.Status, order.FillPrice?.Amount));
        var portfolio = await client.GetFromJsonAsync<PortfolioDto>($"/api/v1/portfolios/{portfolioId}", ApiFactory.Json, Ct);
        Assert.Equal(95_800m, portfolio!.Cash.Amount);
    }

    [Fact]
    public async Task Selling_shares_bought_earlier_closes_the_position_and_returns_the_cash()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync(cash: 100_000m);
        await client.PlaceAsync(OrderClient.MarketOrder(portfolioId, "Buy", 10), OrderClient.NewKey());

        var response = await client.PlaceAsync(OrderClient.MarketOrder(portfolioId, "Sell", 10), OrderClient.NewKey());

        Assert.Equal(OrderStatus.Filled, (await response.ReadOrderAsync()).Status);
        var portfolio = await client.GetFromJsonAsync<PortfolioDto>($"/api/v1/portfolios/{portfolioId}", ApiFactory.Json, Ct);
        Assert.Equal(100_000m, portfolio!.Cash.Amount);
        Assert.Empty(portfolio.Positions);
    }

    [Fact]
    public async Task Limit_order_without_a_price_is_a_validation_problem()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync();
        var body = new { portfolioId, symbol = "MSFT", side = "Buy", type = "Limit", quantity = 1 };

        var response = await client.PlaceAsync(body, OrderClient.NewKey());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.ReadProblemAsync();
        Assert.Equal("validation_failed", problem.GetProperty("code").GetString());
        Assert.True(problem.GetProperty("errors").TryGetProperty("limitPrice", out _));
    }

    [Fact]
    public async Task Missing_idempotency_key_is_a_validation_problem()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync();

        var response = await client.PlaceAsync(OrderClient.LimitBuy(portfolioId), idempotencyKey: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadProblemAsync()).GetProperty("errors").TryGetProperty("idempotencyKey", out _));
    }

    [Theory]
    [InlineData("""{"portfolioId":"7d0c0f4e-0000-0000-0000-000000000001","symbol":"MSFT","type":"Market","quantity":1}""")] // side missing
    [InlineData("""{"portfolioId":"7d0c0f4e-0000-0000-0000-000000000001","symbol":"MSFT","side":"Buy","type":"Market","quantity":1,"status":"Filled"}""")] // unknown field
    [InlineData("""{"portfolioId":"7d0c0f4e-0000-0000-0000-000000000001","symbol":"MSFT","side":1,"type":"Market","quantity":1}""")] // numeric enum
    [InlineData("""{"portfolioId":"7d0c0f4e-0000-0000-0000-000000000001","symbol":"MSFT","side":"Buy","type":"Market","quantity":"1"}""")] // quoted number
    public async Task Malformed_bodies_are_rejected_with_400(string json)
    {
        var (client, _) = await api.TraderWithPortfolioAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders")
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            Headers = { { "Idempotency-Key", OrderClient.NewKey() } },
        };

        var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await api.QueryAsync(db => db.Orders.CountAsync(o => o.PortfolioId == new Domain.Portfolios.PortfolioId(Guid.Parse("7d0c0f4e-0000-0000-0000-000000000001")), Ct)));
    }

    [Fact]
    public async Task Breaking_a_business_rule_is_422_with_its_code_and_is_audited()
    {
        var (client, portfolioId) = await api.TraderWithPortfolioAsync(cash: 1_000m);

        var response = await client.PlaceAsync(OrderClient.LimitBuy(portfolioId, quantity: 10, limit: 420m), OrderClient.NewKey());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("portfolio.insufficient_cash", (await response.ReadProblemAsync()).GetProperty("code").GetString());

        var failure = await api.QueryAsync(db => db.AuditEntries.SingleAsync(a => a.EntityId == portfolioId.ToString(), Ct));
        Assert.Equal("command.failed", failure.Action);
        Assert.Contains("portfolio.insufficient_cash", failure.Details, StringComparison.Ordinal);
        Assert.Equal(0, await api.QueryAsync(db => db.Orders.CountAsync(o => o.PortfolioId == new Domain.Portfolios.PortfolioId(portfolioId), Ct)));
    }

    [Fact]
    public async Task Unknown_portfolio_is_404()
    {
        var (client, _) = await api.TraderWithPortfolioAsync();

        var response = await client.PlaceAsync(OrderClient.LimitBuy(Guid.NewGuid()), OrderClient.NewKey());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("portfolio.not_found", (await response.ReadProblemAsync()).GetProperty("code").GetString());
    }
}
