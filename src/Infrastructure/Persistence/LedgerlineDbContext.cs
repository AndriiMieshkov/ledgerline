using Ledgerline.Domain.Auditing;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Domain.Primitives;
using Ledgerline.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Infrastructure.Persistence;

public sealed class LedgerlineDbContext(DbContextOptions<LedgerlineDbContext> options, IDomainEventDispatcher dispatcher)
    : DbContext(options)
{
    public DbSet<Portfolio> Portfolios => Set<Portfolio>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<Instrument> Instruments => Set<Instrument>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    /// <summary>
    /// Saves, then dispatches the domain events the saved aggregates raised. Events are dispatched
    /// only after the save succeeded, so handlers never react to changes that were rolled back.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnsureAuditEntriesAreAppendOnly();

        var raisers = ChangeTracker.Entries<IHasDomainEvents>()
            .Select(entry => entry.Entity)
            .Where(aggregate => aggregate.DomainEvents.Count > 0)
            .ToList();
        var domainEvents = raisers.SelectMany(aggregate => aggregate.DomainEvents).ToList();

        var written = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        raisers.ForEach(aggregate => aggregate.ClearDomainEvents());
        if (domainEvents.Count > 0)
        {
            await dispatcher.DispatchAsync(domainEvents, cancellationToken);
        }

        return written;
    }

    /// <summary>Synchronous saves would skip event dispatch; every caller uses the async path.</summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new NotSupportedException("Use SaveChangesAsync so domain events are dispatched.");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LedgerlineDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // One rule for every amount: decimal(18,4), matching Money.Scale.
        configurationBuilder.Properties<decimal>().HavePrecision(18, Money.Scale);

        configurationBuilder.Properties<Symbol>().HaveConversion<SymbolConverter>()
            .HaveMaxLength(Symbol.MaxLength).AreUnicode(false);
        configurationBuilder.Properties<Currency>().HaveConversion<CurrencyConverter>()
            .HaveMaxLength(3).AreFixedLength().AreUnicode(false);
        configurationBuilder.Properties<Quantity>().HaveConversion<QuantityConverter>();
        configurationBuilder.Properties<OrderId>().HaveConversion<OrderIdConverter>();
        configurationBuilder.Properties<PortfolioId>().HaveConversion<PortfolioIdConverter>();
    }

    private void EnsureAuditEntriesAreAppendOnly()
    {
        if (ChangeTracker.Entries<AuditEntry>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Audit entries are append-only and cannot be changed or deleted.");
        }
    }
}
