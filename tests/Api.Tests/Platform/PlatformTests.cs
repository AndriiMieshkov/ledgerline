using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ledgerline.Api.Tests.Orders;
using Ledgerline.Application.Abstractions;
using Microsoft.AspNetCore.Hosting;

namespace Ledgerline.Api.Tests.Platform;

public sealed class PlatformTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_safe_correlation_id_is_echoed_in_the_header_and_the_problem_body()
    {
        var (client, _) = await api.SignedInAsync(Roles.Viewer);
        client.DefaultRequestHeaders.Add("X-Correlation-ID", "support-ticket-42");

        var response = await client.GetAsync($"/api/v1/portfolios/{Guid.NewGuid()}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("support-ticket-42", response.Headers.GetValues("X-Correlation-ID").Single());
        Assert.Equal("support-ticket-42", (await response.ReadProblemAsync()).GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task An_unsafe_correlation_id_is_replaced()
    {
        var client = api.AnonymousClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Correlation-ID", "x\" injected=1 <script>");

        var response = await client.GetAsync("/health/live", Ct);

        var echoed = response.Headers.GetValues("X-Correlation-ID").Single();
        Assert.DoesNotContain("script", echoed, StringComparison.Ordinal);
        Assert.Matches("^[A-Za-z0-9._-]+$", echoed);
    }

    [Fact]
    public async Task Unknown_routes_answer_with_problem_details()
    {
        var (client, _) = await api.SignedInAsync(Roles.Viewer);

        var response = await client.GetAsync("/api/v1/nothing-here", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("http.404", (await response.ReadProblemAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Development_serves_an_openapi_3_1_document_for_the_v1_api()
    {
        using var development = api.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

        var document = await ApiFactory.Client(development).GetFromJsonAsync<JsonElement>("/openapi/v1.json", Ct);

        Assert.StartsWith("3.1", document.GetProperty("openapi").GetString(), StringComparison.Ordinal);
        var paths = document.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/v1/orders", out _));
        Assert.True(paths.TryGetProperty("/api/v1/orders/{orderId}/cancel", out _));
        Assert.True(paths.TryGetProperty("/api/v1/portfolios/{portfolioId}", out _));
    }

    [Fact]
    public async Task Production_does_not_publish_the_openapi_document()
    {
        var response = await api.AnonymousClient().GetAsync("/openapi/v1.json", Ct);

        // No endpoint exists in Production, so the deny-by-default policy answers first.
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.Unauthorized });
    }
}
