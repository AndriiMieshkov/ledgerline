using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Domain.Primitives;
using Ledgerline.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Ledgerline.Api.Tests.ApiFactory))]

namespace Ledgerline.Api.Tests;

/// <summary>
/// The real API in memory (Production environment) against one shared SQL Server container,
/// migrated once. Tests stay independent by creating their own portfolios.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly MsSqlContainer _database = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-CU11-GDR1-ubuntu-24.04").Build();

    private string ConnectionString => new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_database.GetConnectionString())
    {
        InitialCatalog = "Ledgerline",
    }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();
        var options = new DbContextOptionsBuilder<LedgerlineDbContext>().UseSqlServer(ConnectionString).Options;
        await using var context = new LedgerlineDbContext(options, new NoDispatch());
        await context.Database.MigrateAsync();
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
    }

    public async Task<Guid> CreatePortfolioAsync(decimal cash = 100_000m, decimal maxPositionValue = 50_000m)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<LedgerlineDbContext>();
        var portfolio = Portfolio.Open("anonymous", "Test", Money.Of(cash, Currency.Usd), Money.Of(maxPositionValue, Currency.Usd), DateTimeOffset.UtcNow);
        context.Portfolios.Add(portfolio);
        await context.SaveChangesAsync();
        return portfolio.Id.Value;
    }

    public async Task<T> QueryAsync<T>(Func<LedgerlineDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<LedgerlineDbContext>());
    }

    public static JsonContent Body(object value) => JsonContent.Create(value, options: Json);

    private sealed class NoDispatch : IDomainEventDispatcher
    {
        public Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
