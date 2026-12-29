using System.Net;
using System.Net.Http.Json;
using Ledgerline.Api.Tests.Orders;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Api.Tests.Auth;

/// <summary>
/// Broken object-level authorisation (OWASP API1): a trader who changes an id in the URL must see
/// the same 404 as for an id that does not exist, and must not change anything.
/// </summary>
public sealed class IdorTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Another_traders_portfolio_and_orders_are_not_found()
    {
        var (attacker, _) = await api.SignedInAsync(Roles.Trader);
        var victim = await api.CreateUserAsync(Roles.Trader);
        var portfolioId = await api.CreatePortfolioAsync(victim.Id);
        var (orderId, version) = await api.CreateOrderAsync(portfolioId);

        Assert.Equal(HttpStatusCode.NotFound, (await attacker.GetAsync($"/api/v1/portfolios/{portfolioId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attacker.GetAsync($"/api/v1/portfolios/{portfolioId}/value-history", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attacker.GetAsync($"/api/v1/portfolios/{portfolioId}/orders", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attacker.GetAsync($"/api/v1/orders/{orderId}", Ct)).StatusCode);

        var place = await attacker.PlaceAsync(OrderClient.LimitBuy(portfolioId, quantity: 1), OrderClient.NewKey());
        Assert.Equal(HttpStatusCode.NotFound, place.StatusCode);

        // Even with the right version, cancelling someone else's order is "not found", and nothing changes.
        var cancel = await attacker.PostAsync($"/api/v1/orders/{orderId}/cancel", ApiFactory.Body(new { version }), Ct);
        Assert.Equal(HttpStatusCode.NotFound, cancel.StatusCode);

        var status = await api.QueryAsync(db => db.Orders.Where(o => o.Id == new OrderId(orderId)).Select(o => o.Status).SingleAsync(Ct));
        Assert.Equal(OrderStatus.Accepted, status);
        Assert.Equal(1, await api.QueryAsync(db => db.Orders.CountAsync(o => o.PortfolioId == new Domain.Portfolios.PortfolioId(portfolioId), Ct)));
    }

    [Fact]
    public async Task A_stale_version_on_someone_elses_order_does_not_reveal_it_with_409()
    {
        var (attacker, _) = await api.SignedInAsync(Roles.Trader);
        var victim = await api.CreateUserAsync(Roles.Trader);
        var (orderId, _) = await api.CreateOrderAsync(await api.CreatePortfolioAsync(victim.Id));

        var response = await attacker.PostAsync($"/api/v1/orders/{orderId}/cancel", ApiFactory.Body(new { version = "AAAAAAAAAAA=" }), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Listing_portfolios_returns_only_the_callers_own()
    {
        var (client, user) = await api.SignedInAsync(Roles.Viewer);
        var mine = await api.CreatePortfolioAsync(user.Id);
        await api.CreatePortfolioAsync((await api.CreateUserAsync(Roles.Trader)).Id);

        var portfolios = await client.GetFromJsonAsync<List<PortfolioDto>>("/api/v1/portfolios", ApiFactory.Json, Ct);

        Assert.Equal([mine], portfolios!.Select(p => p.Id));
    }

    [Fact]
    public async Task An_admin_reads_any_portfolio_but_cannot_trade_on_it()
    {
        var (admin, _) = await api.SignedInAsync(Roles.Admin);
        var portfolioId = await api.CreatePortfolioAsync((await api.CreateUserAsync(Roles.Trader)).Id);

        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/v1/portfolios/{portfolioId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PlaceAsync(OrderClient.LimitBuy(portfolioId), OrderClient.NewKey())).StatusCode);
    }
}
