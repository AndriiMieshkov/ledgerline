using Ledgerline.Application.Common;
using Ledgerline.Domain.Orders;

namespace Ledgerline.Application.Abstractions.Persistence;

/// <summary>Read side (CQRS-lite): untracked queries that return DTOs directly.</summary>
public interface IPortfolioQueries
{
    Task<PortfolioDto?> GetAsync(Guid portfolioId, CancellationToken cancellationToken);
}

public interface IOrderQueries
{
    Task<OrderDto?> GetAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Returns <c>null</c> when the portfolio does not exist; newest orders first.</summary>
    Task<PagedList<OrderDto>?> ListAsync(Guid portfolioId, OrderStatus? status, int page, int pageSize, CancellationToken cancellationToken);
}
