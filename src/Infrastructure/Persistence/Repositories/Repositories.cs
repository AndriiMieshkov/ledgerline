using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Domain.Auditing;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Infrastructure.Persistence.Repositories;

internal sealed class PortfolioRepository(LedgerlineDbContext context) : IPortfolioRepository
{
    public Task<Portfolio?> GetAsync(PortfolioId id, CancellationToken cancellationToken) =>
        context.Portfolios.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
}

internal sealed class OrderRepository(LedgerlineDbContext context) : IOrderRepository
{
    public Task<Order?> GetAsync(OrderId id, CancellationToken cancellationToken) =>
        context.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public void EnsureVersion(Order order, byte[] expectedVersion)
    {
        if (!GetVersion(order).AsSpan().SequenceEqual(expectedVersion))
        {
            throw new ConcurrencyConflictException("The order was changed since the version the client sent.");
        }
    }

    public void Add(Order order) => context.Orders.Add(order);

    public byte[] GetVersion(Order order) =>
        context.Entry(order).Property<byte[]>(ShadowProperties.RowVersion).CurrentValue
        ?? throw new InvalidOperationException("The order has not been saved yet.");
}

internal sealed class InstrumentRepository(LedgerlineDbContext context) : IInstrumentRepository
{
    public Task<Instrument?> GetAsync(Symbol symbol, CancellationToken cancellationToken) =>
        context.Instruments.FirstOrDefaultAsync(i => i.Id == symbol, cancellationToken);

    public async Task<IReadOnlyList<Instrument>> ListAsync(CancellationToken cancellationToken) =>
        await context.Instruments.OrderBy(i => i.Id).ToListAsync(cancellationToken);
}

internal sealed class AuditLog(LedgerlineDbContext context) : IAuditLog
{
    public void Add(AuditEntry entry) => context.AuditEntries.Add(entry);
}
