namespace Ledgerline.Domain.Primitives;

/// <summary>Something that happened in the domain. Raised by aggregates, dispatched after a successful save.</summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}
