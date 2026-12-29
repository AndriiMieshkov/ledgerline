using FluentValidation;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;

namespace Ledgerline.Application.Portfolios;

public sealed record GetValueHistoryQuery(Guid PortfolioId, ValueRange Range) : IQuery<ValueHistoryDto>;

internal sealed class GetValueHistoryValidator : AbstractValidator<GetValueHistoryQuery>
{
    public GetValueHistoryValidator() => RuleFor(q => q.Range).IsInEnum();
}

internal sealed class GetValueHistoryHandler(IPortfolioQueries queries, ICurrentUser currentUser, TimeProvider clock)
    : IQueryHandler<GetValueHistoryQuery, ValueHistoryDto>
{
    public async Task<Result<ValueHistoryDto>> HandleAsync(GetValueHistoryQuery query, CancellationToken cancellationToken)
    {
        var from = clock.GetUtcNow() - query.Range.Length();
        var step = query.Range.StepMinutes();
        return await queries.ListValuesAsync(query.PortfolioId, currentUser.ReadScope(), from, step, cancellationToken) is { } points
            ? new ValueHistoryDto(query.Range, from, step, points)
            : ApplicationErrors.PortfolioNotFound;
    }
}
