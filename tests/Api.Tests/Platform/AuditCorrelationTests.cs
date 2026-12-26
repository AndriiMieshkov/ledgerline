using System.Net;
using System.Net.Http.Json;
using Ledgerline.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Api.Tests.Platform;

/// <summary>An audit row can be traced to the request that caused it, and from there to its log lines.</summary>
public sealed class AuditCorrelationTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Successful_and_failed_commands_carry_the_id_of_their_request()
    {
        var (client, user) = await api.SignedInAsync(Roles.Trader);
        var portfolioId = await api.CreatePortfolioAsync(user.Id);
        var (orderId, version) = await api.CreateOrderAsync(portfolioId);

        await CancelAsync(client, orderId, version, HttpStatusCode.OK, "cancel-ok");
        var unknown = Guid.NewGuid();
        await CancelAsync(client, unknown, version, HttpStatusCode.NotFound, "cancel-unknown");

        Assert.Equal("cancel-ok", await CorrelationOfAsync("order.cancelled", orderId.ToString()));
        Assert.Equal("cancel-unknown", await CorrelationOfAsync("command.failed", unknown.ToString()));
    }

    [Fact]
    public async Task Sign_ins_carry_the_id_the_response_reports()
    {
        var user = await api.CreateUserAsync(Roles.Viewer);

        var response = await api.AnonymousClient().PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = user.Password }, Ct);

        Assert.Equal(response.Headers.GetValues("X-Correlation-ID").Single(), await CorrelationOfAsync("auth.signed_in", user.Id));
    }

    private static async Task CancelAsync(HttpClient client, Guid orderId, string version, HttpStatusCode expected, string correlationId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/orders/{orderId}/cancel") { Content = ApiFactory.Body(new { version }) };
        request.Headers.Add("X-Correlation-ID", correlationId);
        Assert.Equal(expected, (await client.SendAsync(request, Ct)).StatusCode);
    }

    private Task<string?> CorrelationOfAsync(string action, string entityId) =>
        api.QueryAsync(db => db.AuditEntries.Where(a => a.Action == action && a.EntityId == entityId).Select(a => a.CorrelationId).SingleAsync(Ct));
}
