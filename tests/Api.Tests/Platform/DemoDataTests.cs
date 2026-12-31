using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ledgerline.Application.Abstractions;
using Ledgerline.Domain.Orders;
using Ledgerline.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ledgerline.Api.Tests.Platform;

public sealed class DemoDataTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Development_seeds_one_demo_user_per_role_with_portfolios()
    {
        using var development = api.With(b => b.UseEnvironment("Development"));
        var client = ApiFactory.Client(development);

        foreach (var role in Roles.All)
        {
            var login = await client.PostAsJsonAsync("/api/v1/auth/login",
                new { email = $"{role}@demo.ledgerline.dev", password = "Ledgerline-demo-2026" }, Ct);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);

            var body = await login.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal([role], body.GetProperty("user").GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        }
    }

    [Fact]
    public async Task Demo_portfolios_hold_shares_and_a_week_of_values_that_meets_the_present()
    {
        using var development = api.With(b => b.UseEnvironment("Development"));
        _ = development.Server;
        var ownerId = await api.QueryAsync(db => db.Users.Where(u => u.Email == "trader@demo.ledgerline.dev").Select(u => u.Id).SingleAsync(Ct));

        var portfolio = await api.QueryAsync(db => db.Portfolios.AsNoTracking().SingleAsync(p => p.OwnerId == ownerId, Ct));
        var values = await api.QueryAsync(db => db.ValueSnapshots.AsNoTracking()
            .Where(s => s.PortfolioId == portfolio.Id).OrderBy(s => s.TakenAt).ToListAsync(Ct));

        var states = await api.QueryAsync(db => db.Orders.AsNoTracking()
            .Where(o => o.PortfolioId == portfolio.Id).Select(o => o.Status).Distinct().ToListAsync(Ct));

        Assert.Equal([OrderStatus.Accepted, OrderStatus.Filled, OrderStatus.Cancelled], states.Order());
        Assert.Equal(4, portfolio.Positions.Count);
        Assert.InRange(values[^1].TakenAt - values[0].TakenAt, TimeSpan.FromDays(6.9), TimeSpan.FromDays(7));
        var prices = await api.QueryAsync(async db => (await db.Instruments.AsNoTracking().ToListAsync(Ct)).ToDictionary(i => i.Symbol, i => i.ReferencePrice));
        var now = portfolio.TotalValue(prices).Amount;
        Assert.InRange(values[^1].Value.Amount, now * 0.99m, now * 1.01m);
    }

    [Fact]
    public void Production_configuration_disables_demo_data_and_has_no_demo_password()
    {
        var options = api.Services.GetRequiredService<IOptions<DemoDataOptions>>().Value;

        Assert.False(options.Enabled);
        Assert.Empty(options.Password);
    }
}
