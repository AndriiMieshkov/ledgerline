using Ledgerline.Domain.Primitives;

namespace Ledgerline.Infrastructure.Persistence;

public interface IDomainEventDispatcher
{
    Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken);
}
