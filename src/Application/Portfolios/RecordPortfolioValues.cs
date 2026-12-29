using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Portfolios;

namespace Ledgerline.Application.Portfolios;

/// <summary>
/// Stores what every portfolio is worth now and deletes the values no chart shows any more; the result
/// is how many were stored. Runs at most once per minute, so a restart stores nothing twice. System
/// work sent by the value recorder; no endpoint exposes it.
/// </summary>
public sealed record RecordPortfolioValuesCommand : ICommand<int>;

internal sealed class RecordPortfolioValuesHandler(
    IValueSnapshotRepository snapshots, IInstrumentRepository instruments, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<RecordPortfolioValuesCommand, int>
{
    public async Task<Result<int>> HandleAsync(RecordPortfolioValuesCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (await snapshots.ExistsAsync(ValueSnapshot.Minute(now), cancellationToken))
        {
            return 0;
        }

        var prices = (await instruments.ListAsync(cancellationToken)).ToDictionary(i => i.Symbol, i => i.ReferencePrice);
        var portfolios = await snapshots.ListPortfoliosAsync(cancellationToken);
        snapshots.AddRange(portfolios.Select(p => ValueSnapshot.Take(p, prices, now)));

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await snapshots.DeleteBeforeAsync(now - ValueRanges.Longest, cancellationToken);
        return portfolios.Count;
    }
}
