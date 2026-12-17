using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Primitives;

namespace Ledgerline.Application.Pipeline;

/// <summary>
/// Turns a broken business rule into an expected failure. Unsaved changes are discarded first, so
/// the audit entry written next cannot carry half-applied state into the database.
/// </summary>
internal sealed class DomainErrorDecorator<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner, IUnitOfWork unitOfWork) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        try
        {
            return await inner.HandleAsync(command, cancellationToken);
        }
        catch (DomainException exception)
        {
            unitOfWork.DiscardChanges();
            return Error.Rule(exception.Error.Code, exception.Error.Message);
        }
    }
}
