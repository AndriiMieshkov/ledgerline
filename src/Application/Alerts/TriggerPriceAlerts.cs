using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;

namespace Ledgerline.Application.Alerts;

/// <summary>
/// Triggers the active alerts, of every owner, that the current prices reach; the result is how many.
/// System work sent by the price simulator; no endpoint exposes it.
/// </summary>
public sealed record TriggerPriceAlertsCommand : ICommand<int>
{
    /// <summary>Alerts per tick. The rest wait for the next one, so a crowded level cannot stall the prices.</summary>
    public const int BatchSize = 500;
}

internal sealed class TriggerPriceAlertsHandler(
    IPriceAlertRepository alerts, IInstrumentRepository instruments, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<TriggerPriceAlertsCommand, int>
{
    public async Task<Result<int>> HandleAsync(TriggerPriceAlertsCommand command, CancellationToken cancellationToken)
    {
        var reached = await alerts.ListReachedAsync(TriggerPriceAlertsCommand.BatchSize, cancellationToken);
        if (reached.Count == 0)
        {
            return 0;
        }

        var prices = (await instruments.ListAsync(cancellationToken)).ToDictionary(i => i.Symbol, i => i.ReferencePrice);
        var now = clock.GetUtcNow();
        var triggered = reached.Count(alert => alert.TryTrigger(prices[alert.Symbol], now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return triggered;
    }
}
