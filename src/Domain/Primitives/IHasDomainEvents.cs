namespace Ledgerline.Domain.Primitives;

/// <summary>Lets persistence collect and clear events without knowing the aggregate type.</summary>
public interface IHasDomainEvents
{
    IReadOnlyList<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
