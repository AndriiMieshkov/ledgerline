using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Orders;

namespace Ledgerline.Application.Orders;

/// <summary>
/// Fills an open limit order if it is marketable at the current reference price. The result says
/// whether it filled. System work with no caller, so there is no ownership check and no endpoint.
/// It is not an <see cref="IAuditedCommand"/>: a failure is retried on every tick and would flood
/// the audit log. The fill itself is audited by <see cref="OrderAuditTrail"/>.
/// </summary>
public sealed record FillRestingOrderCommand(Guid OrderId) : ICommand<bool>;

internal sealed class FillRestingOrderHandler(
    IOrderRepository orders,
    IPortfolioRepository portfolios,
    IInstrumentRepository instruments,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<FillRestingOrderCommand, bool>
{
    public async Task<Result<bool>> HandleAsync(FillRestingOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(new OrderId(command.OrderId), cancellationToken);
        if (order is null)
        {
            return ApplicationErrors.OrderNotFound;
        }

        // The order may have been cancelled, or the price moved back, since it was listed.
        if (order.Status != OrderStatus.Accepted)
        {
            return false;
        }

        var portfolio = await portfolios.GetAsync(order.PortfolioId, cancellationToken);
        var instrument = await instruments.GetAsync(order.Symbol, cancellationToken);
        if (portfolio is null || instrument is null)
        {
            throw new InvalidOperationException("An order without its portfolio or instrument breaks referential integrity.");
        }

        if (!PaperExecution.TryFill(portfolio, order, instrument, clock.GetUtcNow()))
        {
            return false;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
