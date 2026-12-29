using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Domain.Portfolios;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Infrastructure.Persistence.Repositories;

internal sealed class ValueSnapshotRepository(LedgerlineDbContext context) : IValueSnapshotRepository
{
    public Task<bool> ExistsAsync(DateTimeOffset takenAt, CancellationToken cancellationToken) =>
        context.ValueSnapshots.AnyAsync(s => s.TakenAt == takenAt, cancellationToken);

    public async Task<IReadOnlyList<Portfolio>> ListPortfoliosAsync(CancellationToken cancellationToken) =>
        await context.Portfolios.AsNoTracking().ToListAsync(cancellationToken);

    public void AddRange(IEnumerable<ValueSnapshot> snapshots) => context.ValueSnapshots.AddRange(snapshots);

    public Task DeleteBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken) =>
        context.ValueSnapshots.Where(s => s.TakenAt < cutoff).ExecuteDeleteAsync(cancellationToken);
}
