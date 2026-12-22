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

public interface IAuditLog
{
    void Add(AuditEntry entry);
}
