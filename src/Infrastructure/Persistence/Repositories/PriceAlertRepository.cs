using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Domain.Alerts;
using Ledgerline.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Infrastructure.Persistence.Repositories;

internal sealed class PriceAlertRepository(LedgerlineDbContext context) : IPriceAlertRepository
{
    public Task<PriceAlert?> GetAsync(PriceAlertId id, CancellationToken cancellationToken) =>
        context.PriceAlerts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<int> CountForUpdateAsync(string ownerId, CancellationToken cancellationToken)
    {
        var resource = $"ledgerline-alerts-{ownerId}";
        await context.Database.ExecuteSqlAsync(
            $"EXEC sp_getapplock @Resource = {resource}, @LockMode = N'Exclusive', @LockOwner = N'Transaction'", cancellationToken);
        return await context.PriceAlerts.CountAsync(a => a.OwnerId == ownerId, cancellationToken);
    }

    public async Task<IReadOnlyList<PriceAlert>> ListReachedAsync(int limit, CancellationToken cancellationToken) =>
        await context.PriceAlerts
            .Where(a => a.TriggeredAt == null)
            .Join(context.Instruments, a => a.Symbol, i => i.Id, (a, i) => new
            {
                Alert = a,
                Price = EF.Property<decimal>(i, InstrumentConfiguration.ReferencePriceField),
            })
            .Where(x => x.Alert.Direction == AlertDirection.Above
                ? x.Price >= x.Alert.TargetPrice.Amount
                : x.Price <= x.Alert.TargetPrice.Amount)
            .OrderBy(x => x.Alert.CreatedAt)
            .ThenBy(x => x.Alert.Id)
            .Take(limit)
            .Select(x => x.Alert)
            .ToListAsync(cancellationToken);

    public void Add(PriceAlert alert) => context.PriceAlerts.Add(alert);

    public void Remove(PriceAlert alert) => context.PriceAlerts.Remove(alert);
}
