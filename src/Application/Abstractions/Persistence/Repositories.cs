using Ledgerline.Domain.Alerts;
using Ledgerline.Domain.Auditing;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;

namespace Ledgerline.Application.Abstractions.Persistence;

public interface IPortfolioRepository
{
    Task<Portfolio?> GetAsync(PortfolioId id, CancellationToken cancellationToken);
}

public interface IOrderRepository
{
    Task<Order?> GetAsync(OrderId id, CancellationToken cancellationToken);

    /// <summary>
    /// Throws <see cref="ConcurrencyConflictException"/> when the stored version differs from the one
    /// the client sent; a change between this check and the save is caught by the row version.
    /// </summary>
    void EnsureVersion(Order order, byte[] expectedVersion);

    void Add(Order order);

    /// <summary>The order's current row version; read after saving to return it to the client.</summary>
    byte[] GetVersion(Order order);
}

public interface IInstrumentRepository
{
    Task<Instrument?> GetAsync(Symbol symbol, CancellationToken cancellationToken);

    /// <summary>Every instrument, ordered by symbol so a seeded price walk is repeatable.</summary>
    Task<IReadOnlyList<Instrument>> ListAsync(CancellationToken cancellationToken);
}

public interface IPriceAlertRepository
{
    Task<PriceAlert?> GetAsync(PriceAlertId id, CancellationToken cancellationToken);

    /// <summary>
    /// Counts an owner's alerts and holds a lock for that owner until the transaction ends, so
    /// parallel requests cannot all pass the limit check.
    /// </summary>
    Task<int> CountForUpdateAsync(string ownerId, CancellationToken cancellationToken);

    /// <summary>Active alerts, of every owner, that the current reference prices reach; oldest first. System use only.</summary>
    Task<IReadOnlyList<PriceAlert>> ListReachedAsync(int limit, CancellationToken cancellationToken);

    void Add(PriceAlert alert);

    void Remove(PriceAlert alert);
}

public interface IValueSnapshotRepository
{
    /// <summary>Whether the snapshots of this minute are already stored.</summary>
    Task<bool> ExistsAsync(DateTimeOffset takenAt, CancellationToken cancellationToken);

    /// <summary>Every portfolio, of every owner, read only. System use only.</summary>
    Task<IReadOnlyList<Portfolio>> ListPortfoliosAsync(CancellationToken cancellationToken);

    void AddRange(IEnumerable<ValueSnapshot> snapshots);

    /// <summary>Deletes older snapshots at once, inside the current transaction.</summary>
    Task DeleteBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken);
}

public interface IAuditLog
{
    void Add(AuditEntry entry);
}
