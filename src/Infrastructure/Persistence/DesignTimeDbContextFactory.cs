using Ledgerline.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ledgerline.Infrastructure.Persistence;

/// <summary>
/// Used only by <c>dotnet ef</c>. Adding a migration needs no database; applying one reads the
/// connection string from <c>LEDGERLINE_MIGRATIONS_CONNECTION</c>.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<LedgerlineDbContext>
{
    public LedgerlineDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("LEDGERLINE_MIGRATIONS_CONNECTION")
                               ?? "Server=localhost;Database=Ledgerline;Encrypt=True;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<LedgerlineDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new LedgerlineDbContext(options, new NoDispatch());
    }

    private sealed class NoDispatch : IDomainEventDispatcher
    {
        public Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
