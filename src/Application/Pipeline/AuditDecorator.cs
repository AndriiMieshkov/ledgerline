using System.Text.Json;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Auditing;

namespace Ledgerline.Application.Pipeline;

/// <summary>
/// Audits failed attempts (broken rules, unknown targets) inside the command's transaction.
/// Successful changes are audited by domain event handlers, so each fact is recorded once.
/// </summary>
internal sealed class AuditDecorator<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IRequestCorrelation correlation,
    TimeProvider clock) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        var result = await inner.HandleAsync(command, cancellationToken);
        if (result.IsSuccess || command is not IAuditedCommand audited)
        {
            return result;
        }

        var details = JsonSerializer.Serialize(new { command = typeof(TCommand).Name, code = result.Error!.Code });
        auditLog.Add(AuditEntry.Record(
            clock.GetUtcNow(), currentUser.Id, "command.failed", audited.AuditEntityType, audited.AuditEntityId,
            correlation.CorrelationId, details));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return result;
    }
}
