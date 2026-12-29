using System.Net;
using System.Net.Http.Headers;
using Ledgerline.Api.Tests.Orders;
using Ledgerline.Application.Abstractions;

namespace Ledgerline.Api.Tests.Auth;

/// <summary>
/// Every endpoint against every role. The caller owns the resources (an admin reads a trader's),
/// so the only thing that varies is the role policy.
/// </summary>
public sealed class AuthorizationMatrixTests(ApiFactory api)
{
    public enum Endpoint { ListPortfolios, GetPortfolio, GetValueHistory, ListOrders, GetOrder, PlaceOrder, CancelOrder, ListInstruments, ListAlerts, CreateAlert, DeleteAlert }

    private const string Anonymous = "anonymous";

    /// <summary>The route each matrix row exercises, as "METHOD /path" with parameters written as {id}.</summary>
    public static string Route(Endpoint endpoint) => endpoint switch
    {
        Endpoint.ListPortfolios => "GET /api/v1/portfolios",
        Endpoint.GetPortfolio => "GET /api/v1/portfolios/{id}",
        Endpoint.GetValueHistory => "GET /api/v1/portfolios/{id}/value-history",
        Endpoint.ListOrders => "GET /api/v1/portfolios/{id}/orders",
        Endpoint.GetOrder => "GET /api/v1/orders/{id}",
        Endpoint.PlaceOrder => "POST /api/v1/orders",
        Endpoint.CancelOrder => "POST /api/v1/orders/{id}/cancel",
        Endpoint.ListInstruments => "GET /api/v1/instruments",
        Endpoint.ListAlerts => "GET /api/v1/alerts",
        Endpoint.CreateAlert => "POST /api/v1/alerts",
        Endpoint.DeleteAlert => "DELETE /api/v1/alerts/{id}",
        _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
    };

    public static TheoryData<Endpoint, string, HttpStatusCode> Matrix() => new()
    {
        { Endpoint.ListPortfolios, Anonymous, HttpStatusCode.Unauthorized },
        { Endpoint.ListPortfolios, Roles.Viewer, HttpStatusCode.OK },
        { Endpoint.ListPortfolios, Roles.Trader, HttpStatusCode.OK },
        { Endpoint.ListPortfolios, Roles.Admin, HttpStatusCode.OK },

        { Endpoint.GetPortfolio, Anonymous, HttpStatusCode.Unauthorized },
        { Endpoint.GetPortfolio, Roles.Viewer, HttpStatusCode.OK },
        { Endpoint.GetPortfolio, Roles.Trader, HttpStatusCode.OK },
        { Endpoint.GetPortfolio, Roles.Admin, HttpStatusCode.OK },

        { Endpoint.GetValueHistory, Anonymous, HttpStatusCode.Unauthorized },
        { Endpoint.GetValueHistory, Roles.Viewer, HttpStatusCode.OK },
        { Endpoint.GetValueHistory, Roles.Trader, HttpStatusCode.OK },
        { Endpoint.GetValueHistory, Roles.Admin, HttpStatusCode.OK },

        { Endpoint.ListOrders, Anonymous, HttpStatusCode.Unauthorized },
        { Endpoint.ListOrders, Roles.Viewer, HttpStatusCode.OK },
        { Endpoint.ListOrders, Roles.Trader, HttpStatusCode.OK },
        { Endpoint.ListOrders, Roles.Admin, HttpStatusCode.OK },

        { Endpoint.GetOrder, Anonymous, HttpStatusCode.Unauthorized },
        { Endpoint.GetOrder, Roles.Viewer, HttpStatusCode.OK },
        { Endpoint.GetOrder, Roles.Trader, HttpStatusCode.OK },
        { Endpoint.GetOrder, Roles.Admin, HttpStatusCode.OK },

        { Endpoint.PlaceOrder, Anonymous, HttpStatusCode.Unauthorized },
        { Endpoint.PlaceOrder, Roles.Viewer, HttpStatusCode.Forbidden },
        { Endpoint.PlaceOrder, Roles.Trader, HttpStatusCode.Created },
        { Endpoint.PlaceOrder, Roles.Admin, HttpStatusCode.Forbidden },

        { Endpoint.CancelOrder, Anonymous, HttpStatusCode.Unauthorized },
        { Endpoint.CancelOrder, Roles.Viewer, HttpStatusCode.Forbidden },
        { Endpoint.CancelOrder, Roles.Trader, HttpStatusCode.OK },
        { Endpoint.CancelOrder, Roles.Admin, HttpStatusCode.Forbidden },

        { Endpoint.ListInstruments, Anonymous, HttpStatusCode.Unauthorized },
        { Endpoint.ListInstruments, Roles.Viewer, HttpStatusCode.OK },
        { Endpoint.ListInstruments, Roles.Trader, HttpStatusCode.OK },
        { Endpoint.ListInstruments, Roles.Admin, HttpStatusCode.OK },

        { Endpoint.ListAlerts, Anonymous, HttpStatusCode.Unauthorized },
        { Endpoint.ListAlerts, Roles.Viewer, HttpStatusCode.OK },
        { Endpoint.ListAlerts, Roles.Trader, HttpStatusCode.OK },
        { Endpoint.ListAlerts, Roles.Admin, HttpStatusCode.OK },

        { Endpoint.CreateAlert, Anonymous, HttpStatusCode.Unauthorized },
        { Endpoint.CreateAlert, Roles.Viewer, HttpStatusCode.Created },
        { Endpoint.CreateAlert, Roles.Trader, HttpStatusCode.Created },
        { Endpoint.CreateAlert, Roles.Admin, HttpStatusCode.Created },

        { Endpoint.DeleteAlert, Anonymous, HttpStatusCode.Unauthorized },
        { Endpoint.DeleteAlert, Roles.Viewer, HttpStatusCode.NoContent },
        { Endpoint.DeleteAlert, Roles.Trader, HttpStatusCode.NoContent },
        { Endpoint.DeleteAlert, Roles.Admin, HttpStatusCode.NoContent },
    };

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Endpoint_answers_each_role_as_specified(Endpoint endpoint, string role, HttpStatusCode expected)
    {
        var (client, ownerId, callerId) = role switch
        {
            Anonymous => await AnonymousCallerAsync(),
            Roles.Admin => await AdminReadingSomeoneElseAsync(),
            _ => await SignedInOwnerAsync(role),
        };
        var portfolioId = await api.CreatePortfolioAsync(ownerId);
        var (orderId, version) = await api.CreateOrderAsync(portfolioId);
        var alertId = await api.CreateAlertAsync(callerId);

        var response = await SendAsync(client, endpoint, portfolioId, orderId, version, alertId);

        Assert.Equal(expected, response.StatusCode);
        if (expected is HttpStatusCode.Unauthorized)
        {
            Assert.Contains(response.Headers.WwwAuthenticate, h => h.Scheme == "Bearer");
        }
    }

    [Fact]
    public async Task A_garbage_bearer_token_is_401()
    {
        var client = api.AnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");

        var response = await client.GetAsync("/api/v1/portfolios", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<(HttpClient Client, string OwnerId, string CallerId)> AnonymousCallerAsync()
    {
        var owner = await api.CreateUserAsync(Roles.Trader);
        return (api.AnonymousClient(), owner.Id, owner.Id);
    }

    private async Task<(HttpClient Client, string OwnerId, string CallerId)> SignedInOwnerAsync(string role)
    {
        var (client, user) = await api.SignedInAsync(role);
        return (client, user.Id, user.Id);
    }

    /// <summary>An admin reads a trader's portfolio, but alerts are always the caller's own.</summary>
    private async Task<(HttpClient Client, string OwnerId, string CallerId)> AdminReadingSomeoneElseAsync()
    {
        var (client, admin) = await api.SignedInAsync(Roles.Admin);
        return (client, (await api.CreateUserAsync(Roles.Trader)).Id, admin.Id);
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client, Endpoint endpoint, Guid portfolioId, Guid orderId, string version, Guid alertId)
    {
        var ct = TestContext.Current.CancellationToken;
        return endpoint switch
        {
            Endpoint.ListPortfolios => client.GetAsync("/api/v1/portfolios", ct),
            Endpoint.GetPortfolio => client.GetAsync($"/api/v1/portfolios/{portfolioId}", ct),
            Endpoint.GetValueHistory => client.GetAsync($"/api/v1/portfolios/{portfolioId}/value-history", ct),
            Endpoint.ListOrders => client.GetAsync($"/api/v1/portfolios/{portfolioId}/orders", ct),
            Endpoint.GetOrder => client.GetAsync($"/api/v1/orders/{orderId}", ct),
            Endpoint.PlaceOrder => client.PlaceAsync(OrderClient.LimitBuy(portfolioId, quantity: 1), OrderClient.NewKey()),
            Endpoint.CancelOrder => client.PostAsync($"/api/v1/orders/{orderId}/cancel", ApiFactory.Body(new { version }), ct),
            Endpoint.ListInstruments => client.GetAsync("/api/v1/instruments", ct),
            Endpoint.ListAlerts => client.GetAsync("/api/v1/alerts", ct),
            Endpoint.CreateAlert => client.PostAsync(
                "/api/v1/alerts", ApiFactory.Body(new { symbol = "MSFT", direction = "Above", targetPrice = 500 }), ct),
            Endpoint.DeleteAlert => client.DeleteAsync($"/api/v1/alerts/{alertId}", ct),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
    }
}
