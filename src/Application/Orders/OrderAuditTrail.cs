using System.Text.Json;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Domain.Auditing;
using Ledgerline.Domain.Orders;

namespace Ledgerline.Application.Orders;

/// <summary>
/// Observer: records every order state change in the audit log. Runs after the order is saved and
/// inside the same transaction, so the order and its audit entry commit or roll back together.
/// </summary>
internal sealed class OrderAuditTrail(IAuditLog auditLog, ICurrentUser currentUser, IRequestCorrelation correlation) :
    IDomainEventHandler<OrderPlaced>,
    IDomainEventHandler<OrderAccepted>,
    IDomainEventHandler<OrderFilled>,
    IDomainEventHandler<OrderCancelled>,
    IDomainEventHandler<OrderRejected>
{
    public Task HandleAsync(OrderPlaced domainEvent, CancellationToken cancellationToken) =>
        Record(domainEvent.OrderId, "order.placed", domainEvent.OccurredAt, new
        {
            symbol = domainEvent.Symbol.Value,
            side = domainEvent.Side.ToString(),
            type = domainEvent.Type.ToString(),
            quantity = domainEvent.Quantity.Value,
        });

    public Task HandleAsync(OrderAccepted domainEvent, CancellationToken cancellationToken) =>
        Record(domainEvent.OrderId, "order.accepted", domainEvent.OccurredAt);

    public Task HandleAsync(OrderFilled domainEvent, CancellationToken cancellationToken) =>
        Record(domainEvent.OrderId, "order.filled", domainEvent.OccurredAt, new
        {
            price = domainEvent.Price.Amount,
            currency = domainEvent.Price.Currency.Code,
        });

    public Task HandleAsync(OrderCancelled domainEvent, CancellationToken cancellationToken) =>
        Record(domainEvent.OrderId, "order.cancelled", domainEvent.OccurredAt);

    public Task HandleAsync(OrderRejected domainEvent, CancellationToken cancellationToken) =>
        Record(domainEvent.OrderId, "order.rejected", domainEvent.OccurredAt, new { reason = domainEvent.ReasonCode });

    private Task Record(OrderId orderId, string action, DateTimeOffset occurredAt, object? details = null)
    {
        auditLog.Add(AuditEntry.Record(
            occurredAt, currentUser.Id, action, nameof(Order), orderId.ToString(), correlation.CorrelationId,
            details is null ? null : JsonSerializer.Serialize(details)));
        return Task.CompletedTask;
    }
}
