using FluentValidation;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Orders;

namespace Ledgerline.Application.Orders;

/// <param name="OrderId">The order to cancel.</param>
/// <param name="Version">The version the client last saw; a different stored version means 409.</param>
public sealed record CancelOrderCommand(Guid OrderId, string Version) : ICommand<OrderDto>, IAuditedCommand
{
    public string AuditEntityType => "Order";

    public string AuditEntityId => OrderId.ToString();
}

internal sealed class CancelOrderValidator : AbstractValidator<CancelOrderCommand>
{
    public CancelOrderValidator()
    {
        RuleFor(c => c.OrderId).NotEmpty();
        RuleFor(c => c.Version).NotEmpty()
            .Must(v => Versions.TryDecode(v) is not null).WithMessage("Version is not a valid order version.");
    }
}

internal sealed class CancelOrderHandler(
    IOrderRepository orders,
    IPortfolioRepository portfolios,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<CancelOrderCommand, OrderDto>
{
    public async Task<Result<OrderDto>> HandleAsync(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(new OrderId(command.OrderId), Versions.TryDecode(command.Version)!, cancellationToken);
        if (order is null)
        {
            return ApplicationErrors.OrderNotFound;
        }

        var portfolio = await portfolios.GetAsync(order.PortfolioId, cancellationToken)
                        ?? throw new InvalidOperationException("An order without its portfolio breaks referential integrity.");

        portfolio.CancelOrder(order, clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return OrderDto.From(order, orders.GetVersion(order));
    }
}
