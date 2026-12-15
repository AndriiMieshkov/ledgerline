using Ledgerline.Domain.Primitives;

namespace Ledgerline.Application.Abstractions;

/// <summary>
/// Reacts to a domain event after the aggregate that raised it has been saved. Handlers run inside
/// the caller's unit of work, so their own writes (for example an audit entry) commit with it.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix",
    Justification = "Established name for the domain event handler pattern; not a .NET event delegate.")]
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}
