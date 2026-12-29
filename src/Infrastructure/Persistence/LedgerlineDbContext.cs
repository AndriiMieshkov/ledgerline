using Ledgerline.Domain.Alerts;
using Ledgerline.Domain.Auditing;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Domain.Primitives;
using Ledgerline.Infrastructure.Identity;
using Ledgerline.Infrastructure.Persistence.Configurations;
using Ledgerline.Infrastructure.Persistence.Converters;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Infrastructure.Persistence;

public sealed class LedgerlineDbContext(DbContextOptions<LedgerlineDbContext> options, IDomainEventDispatcher dispatcher)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Portfolio> Portfolios => Set<Portfolio>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<Instrument> Instruments => Set<Instrument>();

    public DbSet<ValueSnapshot> ValueSnapshots => Set<ValueSnapshot>();

    public DbSet<PriceAlert> PriceAlerts => Set<PriceAlert>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    internal DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    private const int MaxDispatchRounds = 5;
    private int _dispatchRound;

    /// <summary>
    /// Saves, then dispatches the domain events the saved aggregates raised. Events are dispatched
    /// only after the save succeeded, so handlers never react to changes that were rolled back.
    /// Whatever the handlers add (audit entries) is saved in a further round, inside the same
    /// transaction when the caller opened one.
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
        if (domainEvents.Count == 0)
        {
            return written;
        }

        if (++_dispatchRound > MaxDispatchRounds)
        {
            throw new InvalidOperationException("Domain event handlers kept raising events; check for a cycle.");
        }

        try
        {
            await dispatcher.DispatchAsync(domainEvents, cancellationToken);
            if (ChangeTracker.HasChanges())
            {
                written += await SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }
        }
        finally
        {
            _dispatchRound--;
        }

        return written;
    }

    /// <summary>Synchronous saves would skip event dispatch; every caller uses the async path.</summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new NotSupportedException("Use SaveChangesAsync so domain events are dispatched.");

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);
        IdentitySchema.Configure(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(LedgerlineDbContext).Assembly);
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
        configurationBuilder.Properties<PriceAlertId>().HaveConversion<PriceAlertIdConverter>();
    }

    private void EnsureAuditEntriesAreAppendOnly()
    {
        if (ChangeTracker.Entries<AuditEntry>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Audit entries are append-only and cannot be changed or deleted.");
        }
    }
}
