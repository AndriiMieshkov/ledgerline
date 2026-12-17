using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;

namespace Ledgerline.Application.Portfolios;

public sealed record GetPortfolioQuery(Guid PortfolioId) : IQuery<PortfolioDto>;

internal sealed class GetPortfolioHandler(IPortfolioQueries queries) : IQueryHandler<GetPortfolioQuery, PortfolioDto>
{
    public async Task<Result<PortfolioDto>> HandleAsync(GetPortfolioQuery query, CancellationToken cancellationToken) =>
        await queries.GetAsync(query.PortfolioId, cancellationToken) is { } portfolio ? portfolio : ApplicationErrors.PortfolioNotFound;
}
