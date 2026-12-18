using FluentValidation;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Orders;

namespace Ledgerline.Application.Orders;

public sealed record GetOrderQuery(Guid OrderId) : IQuery<OrderDto>;

internal sealed class GetOrderHandler(IOrderQueries queries, ICurrentUser currentUser) : IQueryHandler<GetOrderQuery, OrderDto>
{
    public async Task<Result<OrderDto>> HandleAsync(GetOrderQuery query, CancellationToken cancellationToken) =>
        await queries.GetAsync(query.OrderId, currentUser.ReadScope(), cancellationToken) is { } order
            ? order
            : ApplicationErrors.OrderNotFound;
}

public sealed record ListOrdersQuery(Guid PortfolioId, OrderStatus? Status, int Page = 1, int PageSize = 20)
    : IQuery<PagedList<OrderDto>>
{
    public const int MaxPageSize = 100;
}

internal sealed class ListOrdersValidator : AbstractValidator<ListOrdersQuery>
{
    public ListOrdersValidator()
    {
        RuleFor(q => q.PortfolioId).NotEmpty();
        RuleFor(q => q.Status).IsInEnum();
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, ListOrdersQuery.MaxPageSize);
    }
}

internal sealed class ListOrdersHandler(IOrderQueries queries, ICurrentUser currentUser) : IQueryHandler<ListOrdersQuery, PagedList<OrderDto>>
{
    public async Task<Result<PagedList<OrderDto>>> HandleAsync(ListOrdersQuery query, CancellationToken cancellationToken) =>
        await queries.ListAsync(query.PortfolioId, currentUser.ReadScope(), query.Status, query.Page, query.PageSize, cancellationToken) is { } page
            ? page
            : ApplicationErrors.PortfolioNotFound;
}
