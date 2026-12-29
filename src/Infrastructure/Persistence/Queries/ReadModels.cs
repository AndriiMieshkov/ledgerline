using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Infrastructure.Persistence.Queries;

internal sealed class PortfolioQueries(LedgerlineDbContext context) : IPortfolioQueries
{
    public async Task<PortfolioDto?> GetAsync(Guid portfolioId, string? ownerId, CancellationToken cancellationToken)
    {
        var portfolio = await Visible(context, ownerId)
            .FirstOrDefaultAsync(p => p.Id == new PortfolioId(portfolioId), cancellationToken);
        return portfolio is null ? null : PortfolioDto.From(portfolio, await PricesAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<PortfolioDto>> ListAsync(string? ownerId, CancellationToken cancellationToken)
    {
        var portfolios = await Visible(context, ownerId).OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(cancellationToken);
        if (portfolios.Count == 0)
        {
            return [];
        }

        var prices = await PricesAsync(cancellationToken);
        return [.. portfolios.Select(p => PortfolioDto.From(p, prices))];
    }

    public async Task<IReadOnlyList<ValuePointDto>?> ListValuesAsync(
        Guid portfolioId, string? ownerId, DateTimeOffset from, int stepMinutes, CancellationToken cancellationToken)
    {
        var id = new PortfolioId(portfolioId);
        if (!await Visible(context, ownerId).AnyAsync(p => p.Id == id, cancellationToken))
        {
            return null;
        }

        // Thinned by the database: a week is over 10,000 rows, the chart shows one per hour.
        var stored = context.ValueSnapshots.AsNoTracking().Where(s => s.PortfolioId == id && s.TakenAt >= from);
        var lastOfEachStep = stored
            .GroupBy(s => EF.Functions.DateDiffMinute(DateTimeOffset.UnixEpoch, s.TakenAt) / stepMinutes)
            .Select(step => step.Max(s => s.TakenAt));
        return await stored
            .Where(s => lastOfEachStep.Contains(s.TakenAt))
            .OrderBy(s => s.TakenAt)
            .Select(s => new ValuePointDto(s.TakenAt, s.Value.Amount))
            .ToListAsync(cancellationToken);
    }

    // The instrument list is small reference data, so one query loads every price.
    private async Task<Dictionary<Symbol, Money>> PricesAsync(CancellationToken cancellationToken) =>
        (await context.Instruments.AsNoTracking().ToListAsync(cancellationToken))
            .ToDictionary(i => i.Symbol, i => i.ReferencePrice);

    /// <summary>The portfolios a reader may see: their own, or all when <paramref name="ownerId"/> is null.</summary>
    internal static IQueryable<Portfolio> Visible(LedgerlineDbContext context, string? ownerId) =>
        ownerId is null
            ? context.Portfolios.AsNoTracking()
            : context.Portfolios.AsNoTracking().Where(p => p.OwnerId == ownerId);
}

internal sealed class InstrumentQueries(LedgerlineDbContext context) : IInstrumentQueries
{
    public async Task<IReadOnlyList<InstrumentDto>> ListAsync(CancellationToken cancellationToken)
    {
        var instruments = await context.Instruments.AsNoTracking().OrderBy(i => i.Id).ToListAsync(cancellationToken);
        return [.. instruments.Select(InstrumentDto.From)];
    }
}

internal sealed class PriceAlertQueries(LedgerlineDbContext context) : IPriceAlertQueries
{
    public async Task<IReadOnlyList<PriceAlertDto>> ListAsync(string ownerId, CancellationToken cancellationToken)
    {
        var alerts = await context.PriceAlerts.AsNoTracking()
            .Where(a => a.OwnerId == ownerId)
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .ToListAsync(cancellationToken);
        return [.. alerts.Select(PriceAlertDto.From)];
    }
}

internal sealed class OrderQueries(LedgerlineDbContext context) : IOrderQueries
{
    public async Task<OrderDto?> GetAsync(Guid orderId, string? ownerId, CancellationToken cancellationToken)
    {
        var row = await WithVersion(VisibleOrders(ownerId).Where(o => o.Id == new OrderId(orderId)))
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : OrderDto.From(row.Order, row.Version);
    }

    public async Task<PagedList<OrderDto>?> ListAsync(
        Guid portfolioId, string? ownerId, OrderStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var id = new PortfolioId(portfolioId);
        if (!await PortfolioQueries.Visible(context, ownerId).AnyAsync(p => p.Id == id, cancellationToken))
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

    // The same rule as PaperExecution.IsMarketable, which decides again before the fill.
    public async Task<IReadOnlyList<Guid>> ListMarketableAsync(CancellationToken cancellationToken)
    {
        var ids = await context.Orders.AsNoTracking()
            .Where(o => o.Status == OrderStatus.Accepted && o.LimitPrice != null)
            .Join(context.Instruments, o => o.Symbol, i => i.Id, (o, i) => new
            {
                Order = o,
                Price = EF.Property<decimal>(i, InstrumentConfiguration.ReferencePriceField),
            })
            .Where(x => x.Order.Side == OrderSide.Buy
                ? x.Price <= x.Order.LimitPrice!.Amount
                : x.Price >= x.Order.LimitPrice!.Amount)
            .OrderBy(x => x.Order.CreatedAt)
            .ThenBy(x => x.Order.Id)
            .Select(x => x.Order.Id)
            .ToListAsync(cancellationToken);
        return [.. ids.Select(id => id.Value)];
    }

    private IQueryable<Order> VisibleOrders(string? ownerId) =>
        ownerId is null
            ? context.Orders.AsNoTracking()
            : context.Orders.AsNoTracking().Where(o =>
                PortfolioQueries.Visible(context, ownerId).Any(p => p.Id == o.PortfolioId));

    private static IQueryable<OrderRow> WithVersion(IQueryable<Order> orders) =>
        orders.Select(o => new OrderRow(o, EF.Property<byte[]>(o, ShadowProperties.RowVersion)));

    private sealed record OrderRow(Order Order, byte[] Version);
}
