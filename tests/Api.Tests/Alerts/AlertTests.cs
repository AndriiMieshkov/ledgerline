using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Alerts;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Api.Tests.Alerts;

/// <summary>Prices stand still on the shared server: MSFT is at 420.</summary>
public sealed class AlertTests(ApiFactory api)
{
    private const string Url = "/api/v1/alerts";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_alert_is_created_active_and_listed_newest_first()
    {
        var (client, _) = await api.SignedInAsync(Roles.Viewer);

        var first = await CreateAsync(client, targetPrice: 430.25m);
        var second = await CreateAsync(client, direction: "Below", targetPrice: 400m);

        Assert.Equal(("MSFT", AlertDirection.Above, new MoneyDto(430.25m, "USD")), (first.Symbol, first.Direction, first.TargetPrice));
        Assert.Null(first.TriggeredAt);
        Assert.Null(first.TriggeredPrice);
        Assert.Equal([second.Id, first.Id], (await ListAsync(client)).Select(a => a.Id));
    }

    [Fact]
    public async Task A_deleted_alert_is_gone()
    {
        var (client, _) = await api.SignedInAsync(Roles.Trader);
        var alert = await CreateAsync(client);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Url}/{alert.Id}", Ct)).StatusCode);

        Assert.Empty(await ListAsync(client));
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"{Url}/{alert.Id}", Ct)).StatusCode);
    }

    [Theory]
    [InlineData(Roles.Trader)]
    [InlineData(Roles.Admin)] // Unlike portfolios, alerts are private from admins too.
    public async Task Someone_elses_alert_is_neither_listed_nor_deletable(string role)
    {
        var (owner, _) = await api.SignedInAsync(Roles.Trader);
        var (other, _) = await api.SignedInAsync(role);
        var alert = await CreateAsync(owner);

        Assert.Empty(await ListAsync(other));
        var foreign = await other.DeleteAsync($"{Url}/{alert.Id}", Ct);
        var missing = await other.DeleteAsync($"{Url}/{Guid.NewGuid()}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(await CodeAsync(missing), await CodeAsync(foreign));
        Assert.Single(await ListAsync(owner));
    }

    [Theory]
    [InlineData("MSFT", "Above", 420, "alert.already_reached")]
    [InlineData("MSFT", "Below", 500, "alert.already_reached")]
    [InlineData("NOPE", "Above", 500, "alert.unknown_instrument")]
    public async Task A_broken_rule_is_422(string symbol, string direction, int targetPrice, string code)
    {
        var (client, _) = await api.SignedInAsync(Roles.Trader);

        var response = await client.PostAsync(Url, ApiFactory.Body(new { symbol, direction, targetPrice }), Ct);

        Assert.Equal((HttpStatusCode.UnprocessableEntity, code), (response.StatusCode, await CodeAsync(response)));
    }

    [Theory]
    [InlineData("""{"symbol":"MSFT","direction":"Above","targetPrice":0}""")]
    [InlineData("""{"symbol":"MSFT","direction":"Above","targetPrice":500.12345}""")]
    [InlineData("""{"symbol":"MS FT","direction":"Above","targetPrice":500}""")]
    [InlineData("""{"symbol":"MSFT","direction":"Sideways","targetPrice":500}""")]
    [InlineData("""{"symbol":"MSFT","targetPrice":500}""")]
    [InlineData("""{"symbol":"MSFT","direction":"Above","targetPrice":500,"ownerId":"someone-else"}""")]
    public async Task A_malformed_request_is_400(string body)
    {
        var (client, _) = await api.SignedInAsync(Roles.Trader);

        var response = await client.PostAsync(Url, new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Parallel_requests_cannot_exceed_the_cap_per_user()
    {
        var (client, user) = await api.SignedInAsync(Roles.Trader);

        var responses = await Task.WhenAll(Enumerable.Range(0, PriceAlert.MaxPerOwner + 5)
            .Select(i => client.PostAsync(Url, ApiFactory.Body(new { symbol = "MSFT", direction = "Above", targetPrice = 430 + i }), Ct)));

        Assert.Equal(PriceAlert.MaxPerOwner, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created), r => Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode));
        Assert.Equal("alert.limit_reached", await CodeAsync(responses.First(r => r.StatusCode != HttpStatusCode.Created)));
        Assert.Equal(PriceAlert.MaxPerOwner, await api.QueryAsync(db => db.PriceAlerts.CountAsync(a => a.OwnerId == user.Id, Ct)));

        // The cap is per user, so it does not affect anyone else.
        await CreateAsync((await api.SignedInAsync(Roles.Trader)).Client);
    }

    [Fact]
    public async Task Creating_alerts_is_rate_limited_per_user_but_reading_is_not()
    {
        using var limited = api.With(b => b.UseSetting("RateLimits:Alerts:PermitLimit", "2"));
        var (client, _) = await api.SignedInAsync(Roles.Trader, limited);
        var (other, _) = await api.SignedInAsync(Roles.Trader, limited);
        await CreateAsync(client);
        await CreateAsync(client);

        var third = await client.PostAsync(Url, ApiFactory.Body(new { symbol = "MSFT", direction = "Above", targetPrice = 430 }), Ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.NotNull(third.Headers.RetryAfter);
        Assert.Equal(2, (await ListAsync(client)).Count);
        await CreateAsync(other);
    }

    private static async Task<PriceAlertDto> CreateAsync(
        HttpClient client, string symbol = "MSFT", string direction = "Above", decimal targetPrice = 430m)
    {
        var response = await client.PostAsync(Url, ApiFactory.Body(new { symbol, direction, targetPrice }), Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PriceAlertDto>(ApiFactory.Json, Ct))!;
    }

    private static async Task<List<PriceAlertDto>> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<PriceAlertDto>>(Url, ApiFactory.Json, Ct))!;

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString();
}
