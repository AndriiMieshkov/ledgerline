using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Infrastructure.Persistence.Queries;

internal sealed class PortfolioQueries(LedgerlineDbContext context) : IPortfolioQueries
{
    public async Task<PortfolioDto?> GetAsync(Guid portfolioId, CancellationToken cancellationToken)
    {
        var portfolio = await context.Portfolios.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == new PortfolioId(portfolioId), cancellationToken);
        return portfolio is null ? null : PortfolioDto.From(portfolio);
    }
}

internal sealed class OrderQueries(LedgerlineDbContext context) : IOrderQueries
{
    public async Task<OrderDto?> GetAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var row = await WithVersion(context.Orders.AsNoTracking().Where(o => o.Id == new OrderId(orderId)))
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : OrderDto.From(row.Order, row.Version);
    }

    public async Task<PagedList<OrderDto>?> ListAsync(
        Guid portfolioId, OrderStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var id = new PortfolioId(portfolioId);
        if (!await context.Portfolios.AnyAsync(p => p.Id == id, cancellationToken))
        {
            return null;
        }

        var orders = context.Orders.AsNoTracking().Where(o => o.PortfolioId == id);
        if (status is not null)
        {
            orders = orders.Where(o => o.Status == status);
        }

        var total = await orders.CountAsync(cancellationToken);
        var rows = await WithVersion(orders
                .OrderByDescending(o => o.CreatedAt)
                .ThenByDescending(o => o.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize))
            .ToListAsync(cancellationToken);

        return new PagedList<OrderDto>([.. rows.Select(r => OrderDto.From(r.Order, r.Version))], page, pageSize, total);
    }

    private static IQueryable<OrderRow> WithVersion(IQueryable<Order> orders) =>
        orders.Select(o => new OrderRow(o, EF.Property<byte[]>(o, ShadowProperties.RowVersion)));

    private sealed record OrderRow(Order Order, byte[] Version);
}
