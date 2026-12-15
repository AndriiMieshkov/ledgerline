using Ledgerline.Domain.Primitives;
using Ledgerline.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Ledgerline.Infrastructure.Tests.SqlServerFixture))]

namespace Ledgerline.Infrastructure.Tests;

/// <summary>
/// One SQL Server container for the whole test assembly, migrated once. Tests stay independent by
/// creating their own portfolios instead of sharing rows. Same image tag as docker-compose.yml.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private const string Image = "mcr.microsoft.com/mssql/server:2025-CU11-GDR1-ubuntu-24.04";

    private readonly MsSqlContainer _container = new MsSqlBuilder(Image).Build();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    public LedgerlineDbContext CreateContext(IDomainEventDispatcher? dispatcher = null)
    {
        var connectionString = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = "Ledgerline",
        }.ConnectionString;

        var options = new DbContextOptionsBuilder<LedgerlineDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new LedgerlineDbContext(options, dispatcher ?? new RecordingDispatcher());
    }
}

/// <summary>Captures dispatched events, and can run a probe at dispatch time.</summary>
public sealed class RecordingDispatcher(Func<IReadOnlyCollection<IDomainEvent>, Task>? onDispatch = null) : IDomainEventDispatcher
{
    public List<IDomainEvent> Dispatched { get; } = [];

    public async Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        Dispatched.AddRange(domainEvents);
        if (onDispatch is not null)
        {
            await onDispatch(domainEvents);
        }
    }
}
