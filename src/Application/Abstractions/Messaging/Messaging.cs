using Ledgerline.Application.Common;

namespace Ledgerline.Application.Abstractions.Messaging;

/// <summary>A request that changes state. Runs inside a transaction and is audited.</summary>
public interface ICommand<TResponse>;

/// <summary>A request that only reads. Never opens a write transaction.</summary>
public interface IQuery<TResponse>;

/// <summary>A command that clients may safely retry with the same idempotency key.</summary>
public interface IIdempotentCommand
{
    string IdempotencyKey { get; }

    /// <summary>The operation the key belongs to; one key may be reused across operations.</summary>
    string IdempotencyScope { get; }
}

/// <summary>A command whose failed attempts are audited against this target.</summary>
public interface IAuditedCommand
{
    string AuditEntityType { get; }

    string AuditEntityId { get; }
}

public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

public interface IQueryHandler<in TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken);
}
