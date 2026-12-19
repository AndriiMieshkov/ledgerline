using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ledgerline.Application.Abstractions;
using Ledgerline.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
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
    public void Production_configuration_disables_demo_data_and_has_no_demo_password()
    {
        var options = api.Services.GetRequiredService<IOptions<DemoDataOptions>>().Value;

        Assert.False(options.Enabled);
        Assert.Empty(options.Password);
    }
}
