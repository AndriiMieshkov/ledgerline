using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;

namespace Ledgerline.Application.Pipeline;

/// <summary>
/// One database transaction per command. Commits when the inner pipeline returns (success or an
/// expected failure, whose only writes are the audit entry and the idempotency record); any
/// exception rolls everything back.
/// </summary>
internal sealed class TransactionDecorator<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner, IUnitOfWork unitOfWork) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var result = await inner.HandleAsync(command, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
