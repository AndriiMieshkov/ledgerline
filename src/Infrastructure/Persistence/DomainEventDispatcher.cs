using System.Collections.Concurrent;
using System.Reflection;
using Ledgerline.Application.Abstractions;
using Ledgerline.Domain.Primitives;
using Microsoft.Extensions.DependencyInjection;

namespace Ledgerline.Infrastructure.Persistence;

/// <summary>Observer: hands each event to every registered <see cref="IDomainEventHandler{TEvent}"/>, in order.</summary>
internal sealed class DomainEventDispatcher(IServiceProvider services) : IDomainEventDispatcher
{
    private static readonly MethodInfo DispatchTypedMethod =
        typeof(DomainEventDispatcher).GetMethod(nameof(DispatchTypedAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly ConcurrentDictionary<Type, Func<IServiceProvider, IDomainEvent, CancellationToken, Task>> Dispatchers = new();

    public async Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvents);

        foreach (var domainEvent in domainEvents)
        {
            var dispatch = Dispatchers.GetOrAdd(domainEvent.GetType(), static type =>
                DispatchTypedMethod.MakeGenericMethod(type)
                    .CreateDelegate<Func<IServiceProvider, IDomainEvent, CancellationToken, Task>>());

            await dispatch(services, domainEvent, cancellationToken);
        }
    }

    private static async Task DispatchTypedAsync<TEvent>(IServiceProvider services, IDomainEvent domainEvent, CancellationToken cancellationToken)
        where TEvent : IDomainEvent
    {
        foreach (var handler in services.GetServices<IDomainEventHandler<TEvent>>())
        {
            await handler.HandleAsync((TEvent)domainEvent, cancellationToken);
        }
    }
}
