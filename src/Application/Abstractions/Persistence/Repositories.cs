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
    /// <summary>
    /// Loads an order for change. Throws <see cref="ConcurrencyConflictException"/> when the stored
    /// version differs from <paramref name="expectedVersion"/>; a change between load and save is
    /// caught by the row version when saving.
    /// </summary>
    Task<Order?> GetAsync(OrderId id, byte[] expectedVersion, CancellationToken cancellationToken);

    void Add(Order order);

    /// <summary>The order's current row version; read after saving to return it to the client.</summary>
    byte[] GetVersion(Order order);
}

public interface IInstrumentRepository
{
    Task<Instrument?> GetAsync(Symbol symbol, CancellationToken cancellationToken);
}

public interface IAuditLog
{
    void Add(AuditEntry entry);
}
