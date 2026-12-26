using FluentValidation;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Alerts;
using Ledgerline.Domain.Common;

namespace Ledgerline.Application.Alerts;

/// <summary>The caller's alerts. Private to their owner: an admin sees only their own too.</summary>
public sealed record ListPriceAlertsQuery : IQuery<IReadOnlyList<PriceAlertDto>>;

internal sealed class ListPriceAlertsHandler(IPriceAlertQueries queries, ICurrentUser currentUser)
    : IQueryHandler<ListPriceAlertsQuery, IReadOnlyList<PriceAlertDto>>
{
    public async Task<Result<IReadOnlyList<PriceAlertDto>>> HandleAsync(ListPriceAlertsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await queries.ListAsync(currentUser.Id, cancellationToken));
}

public sealed record CreatePriceAlertCommand(string Symbol, AlertDirection Direction, decimal TargetPrice) : ICommand<PriceAlertDto>;

internal sealed class CreatePriceAlertValidator : AbstractValidator<CreatePriceAlertCommand>
{
    public CreatePriceAlertValidator()
    {
        RuleFor(c => c.Symbol).NotEmpty().MaximumLength(Symbol.MaxLength).Matches("^[A-Za-z][A-Za-z0-9.-]*$");
        RuleFor(c => c.Direction).IsInEnum();
        RuleFor(c => c.TargetPrice).GreaterThan(0m).PrecisionScale(18, Money.Scale, ignoreTrailingZeros: true);
    }
}

internal sealed class CreatePriceAlertHandler(
    IPriceAlertRepository alerts,
    IInstrumentRepository instruments,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock) : ICommandHandler<CreatePriceAlertCommand, PriceAlertDto>
{
    public async Task<Result<PriceAlertDto>> HandleAsync(CreatePriceAlertCommand command, CancellationToken cancellationToken)
    {
        var instrument = await instruments.GetAsync(Symbol.Of(command.Symbol), cancellationToken);
        if (instrument is null)
        {
            return ApplicationErrors.UnknownAlertInstrument;
        }

        var alert = PriceAlert.Create(currentUser.Id, instrument, command.Direction, command.TargetPrice, clock.GetUtcNow());
        if (await alerts.CountForUpdateAsync(currentUser.Id, cancellationToken) >= PriceAlert.MaxPerOwner)
        {
            return ApplicationErrors.TooManyAlerts;
        }

        alerts.Add(alert);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PriceAlertDto.From(alert);
    }
}

public sealed record DeletePriceAlertCommand(Guid AlertId) : ICommand<bool>, IAuditedCommand
{
    public string AuditEntityType => "PriceAlert";

    public string AuditEntityId => AlertId.ToString();
}

internal sealed class DeletePriceAlertHandler(IPriceAlertRepository alerts, IUnitOfWork unitOfWork, ICurrentUser currentUser)
    : ICommandHandler<DeletePriceAlertCommand, bool>
{
    public async Task<Result<bool>> HandleAsync(DeletePriceAlertCommand command, CancellationToken cancellationToken)
    {
        var alert = await alerts.GetAsync(new PriceAlertId(command.AlertId), cancellationToken);
        if (alert is null || !currentUser.CanChange(alert.OwnerId))
        {
            return ApplicationErrors.AlertNotFound;
        }

        alerts.Remove(alert);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
