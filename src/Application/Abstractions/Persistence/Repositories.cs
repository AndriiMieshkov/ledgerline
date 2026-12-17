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
    /// Loads an order for change. When <paramref name="expectedVersion"/> is given, saving fails with
    /// <see cref="ConcurrencyConflictException"/> if someone else changed the order since that version.
    /// </summary>
    Task<Order?> GetAsync(OrderId id, byte[]? expectedVersion, CancellationToken cancellationToken);

    void Add(Order order);
}

public interface IInstrumentRepository
{
    Task<Instrument?> GetAsync(Symbol symbol, CancellationToken cancellationToken);
}

public interface IAuditLog
{
    void Add(AuditEntry entry);
}
