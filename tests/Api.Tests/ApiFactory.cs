using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ledgerline.Domain.Alerts;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Domain.Primitives;
using Ledgerline.Infrastructure.Identity;
using Ledgerline.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Ledgerline.Api.Tests.ApiFactory))]

namespace Ledgerline.Api.Tests;

public sealed record TestUser(string Id, string Email, string Password, string Role);

/// <summary>
/// The real API in memory (Production environment) against one shared SQL Server container,
/// migrated once. Tests stay independent by creating their own users and portfolios.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AllowedOrigin = "https://app.ledgerline.test";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static readonly string SigningKey = NewKey();

    private readonly MsSqlContainer _database = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-CU11-GDR1-ubuntu-24.04").Build();

    private string ConnectionString => ConnectionStringFor("Ledgerline");

    private string ConnectionStringFor(string database) =>
        new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_database.GetConnectionString()) { InitialCatalog = database }.ConnectionString;

    public static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();
        await CreateDatabaseAsync("Ledgerline");

        // WebApplicationFactory starts lazily and without a lock, so parallel tests could start two
        // servers and split in-memory state such as hub connections. Start the one server here.
        _ = Server;
    }

    /// <summary>A migrated database of its own, for tests that change shared data such as prices. Returns its connection string.</summary>
    public async Task<string> CreateDatabaseAsync(string name)
    {
        var connectionString = ConnectionStringFor(name);
        var options = new DbContextOptionsBuilder<LedgerlineDbContext>().UseSqlServer(connectionString).Options;
        await using var context = new LedgerlineDbContext(options, new NoDispatch());
        await context.Database.MigrateAsync();
        return connectionString;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("Database:ConnectionString", ConnectionString);
        builder.UseSetting("Jwt:ActiveKeyId", "k1");
        builder.UseSetting("Jwt:SigningKeys:0:Id", "k1");
        builder.UseSetting("Jwt:SigningKeys:0:Secret", SigningKey);
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin);
        // Prices stand still for the shared server; PriceSimulatorTests has its own server and database.
        builder.UseSetting("PriceSimulator:Enabled", "false");
        builder.UseSetting("ValueRecorder:Enabled", "false");
        // Generous limits for the shared server; rate limiting has its own server in RateLimitTests.
        builder.UseSetting("RateLimits:Default:Burst", "10000");
        builder.UseSetting("RateLimits:Login:PermitLimit", "10000");
        builder.UseSetting("RateLimits:Login:WindowSeconds", "60");
        builder.UseSetting("RateLimits:Refresh:PermitLimit", "10000");
        builder.UseSetting("RateLimits:Refresh:WindowSeconds", "60");
        builder.UseSetting("RateLimits:Orders:PermitLimit", "10000");
        builder.UseSetting("RateLimits:Orders:WindowSeconds", "60");
        builder.UseSetting("RateLimits:Alerts:PermitLimit", "10000");
        builder.UseSetting("RateLimits:Alerts:WindowSeconds", "60");
    }

    /// <summary>HTTPS so the Secure refresh cookie is stored and sent back.</summary>
    public static HttpClient Client(WebApplicationFactory<Program> factory, bool handleCookies = true) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = handleCookies,
            AllowAutoRedirect = false,
        });

    public HttpClient AnonymousClient() => Client(this);

    public async Task<TestUser> CreateUserAsync(string role)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"{role}-{Guid.NewGuid():N}@ledgerline.test";
        var password = $"Ledger-{Guid.NewGuid():N}-A1";
        var user = new ApplicationUser { UserName = email, Email = email };

        Check(await users.CreateAsync(user, password));
        Check(await users.AddToRoleAsync(user, role));
        return new TestUser(user.Id, email, password, role);

        static void Check(IdentityResult result) =>
            Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(e => e.Description)));
    }

    /// <summary>A client signed in as a new user with <paramref name="role"/>.</summary>
    public async Task<(HttpClient Client, TestUser User)> SignedInAsync(string role, WebApplicationFactory<Program>? factory = null)
    {
        var user = await CreateUserAsync(role);
        var client = Client(factory ?? this);
        var token = await SignInAsync(client, user);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, user);
    }

    public static async Task<string> SignInAsync(HttpClient client, TestUser user)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = user.Password }, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        return body.GetProperty("accessToken").GetString()!;
    }

    public async Task<Guid> CreatePortfolioAsync(string ownerId, decimal cash = 100_000m, decimal maxPositionValue = 50_000m)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<LedgerlineDbContext>();
        var portfolio = Portfolio.Open(ownerId, "Test", Money.Of(cash, Currency.Usd), Money.Of(maxPositionValue, Currency.Usd), DateTimeOffset.UtcNow);
        context.Portfolios.Add(portfolio);
        await context.SaveChangesAsync();
        return portfolio.Id.Value;
    }

    /// <summary>An accepted MSFT buy in the portfolio, created through the domain (any owner, any role).</summary>
    public async Task<(Guid OrderId, string Version)> CreateOrderAsync(Guid portfolioId)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<LedgerlineDbContext>();
        var portfolio = await context.Portfolios.SingleAsync(p => p.Id == new PortfolioId(portfolioId));
        var msft = await context.Instruments.SingleAsync(i => i.Id == Symbol.Of("MSFT"));
        var order = portfolio.PlaceOrder(msft, OrderSide.Buy, OrderType.Limit, Quantity.Of(1), Money.Of(420m, Currency.Usd), DateTimeOffset.UtcNow);
        order.Accept(DateTimeOffset.UtcNow);
        context.Orders.Add(order);
        await context.SaveChangesAsync();
        var version = context.Entry(order).Property<byte[]>("RowVersion").CurrentValue!;
        return (order.Id.Value, Convert.ToBase64String(version));
    }

    /// <summary>An active MSFT alert, created through the domain.</summary>
    public async Task<Guid> CreateAlertAsync(string ownerId)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<LedgerlineDbContext>();
        var msft = await context.Instruments.SingleAsync(i => i.Id == Symbol.Of("MSFT"));
        var alert = PriceAlert.Create(ownerId, msft, AlertDirection.Above, 500m, DateTimeOffset.UtcNow);
        context.PriceAlerts.Add(alert);
        await context.SaveChangesAsync();
        return alert.Id.Value;
    }

    public async Task<T> QueryAsync<T>(Func<LedgerlineDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<LedgerlineDbContext>());
    }

    /// <summary>A second server on the same database with its own settings or services.</summary>
    public WebApplicationFactory<Program> With(Action<IWebHostBuilder> configure) => WithWebHostBuilder(configure);

    public WebApplicationFactory<Program> WithClock(TimeProvider clock) =>
        With(builder => builder.ConfigureTestServices(services => services.AddSingleton(clock)));

    public static JsonContent Body(object value) => JsonContent.Create(value, options: Json);

    private sealed class NoDispatch : IDomainEventDispatcher
    {
        public Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
