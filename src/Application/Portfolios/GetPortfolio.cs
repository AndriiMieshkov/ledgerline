using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;

namespace Ledgerline.Application.Portfolios;

public sealed record GetPortfolioQuery(Guid PortfolioId) : IQuery<PortfolioDto>;

internal sealed class GetPortfolioHandler(IPortfolioQueries queries, ICurrentUser currentUser) : IQueryHandler<GetPortfolioQuery, PortfolioDto>
{
    public async Task<Result<PortfolioDto>> HandleAsync(GetPortfolioQuery query, CancellationToken cancellationToken) =>
        await queries.GetAsync(query.PortfolioId, currentUser.ReadScope(), cancellationToken) is { } portfolio
            ? portfolio
            : ApplicationErrors.PortfolioNotFound;
}

/// <summary>The caller's own portfolios (every portfolio for an admin).</summary>
public sealed record ListPortfoliosQuery : IQuery<IReadOnlyList<PortfolioDto>>;

internal sealed class ListPortfoliosHandler(IPortfolioQueries queries, ICurrentUser currentUser)
    : IQueryHandler<ListPortfoliosQuery, IReadOnlyList<PortfolioDto>>
{
    public async Task<Result<IReadOnlyList<PortfolioDto>>> HandleAsync(ListPortfoliosQuery query, CancellationToken cancellationToken) =>
        Result.Success(await queries.ListAsync(currentUser.ReadScope(), cancellationToken));
}
