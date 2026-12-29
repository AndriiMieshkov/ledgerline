using Ledgerline.Api.Auth;
using Ledgerline.Api.Http;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Common;
using Ledgerline.Application.Orders;
using Ledgerline.Application.Portfolios;
using Ledgerline.Domain.Orders;

namespace Ledgerline.Api.Endpoints;

internal static class PortfolioEndpoints
{
    public static RouteGroupBuilder MapPortfolios(this RouteGroupBuilder api)
    {
        var portfolios = api.MapGroup("/portfolios").WithTags("Portfolios").RequireAuthorization(Policies.ReadPortfolios);

        portfolios.MapGet("/", ListAsync)
            .WithName("ListPortfolios")
            .WithSummary("The caller's portfolios (every portfolio for an admin).")
            .Produces<IReadOnlyList<PortfolioDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        portfolios.MapGet("/{portfolioId:guid}", GetAsync)
            .WithName("GetPortfolio")
            .Produces<PortfolioDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        portfolios.MapGet("/{portfolioId:guid}/value-history", GetValueHistoryAsync)
            .WithName("GetValueHistory")
            .WithSummary("What the portfolio was worth over the last hour, day (default) or week, oldest first.")
            .Produces<ValueHistoryDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        portfolios.MapGet("/{portfolioId:guid}/orders", ListOrdersAsync)
            .WithName("ListOrders")
            .WithSummary("Orders of a portfolio, newest first.")
            .Produces<PagedList<OrderDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return api;
    }

    private static async Task<IResult> ListAsync(
        IQueryHandler<ListPortfoliosQuery, IReadOnlyList<PortfolioDto>> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListPortfoliosQuery(), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }

    private static async Task<IResult> GetAsync(
        Guid portfolioId, IQueryHandler<GetPortfolioQuery, PortfolioDto> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetPortfolioQuery(portfolioId), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }

    private static async Task<IResult> GetValueHistoryAsync(
        Guid portfolioId,
        ValueRange? range,
        IQueryHandler<GetValueHistoryQuery, ValueHistoryDto> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetValueHistoryQuery(portfolioId, range ?? ValueRange.Day), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }

    private static async Task<IResult> ListOrdersAsync(
        Guid portfolioId,
        OrderStatus? status,
        int? page,
        int? pageSize,
        IQueryHandler<ListOrdersQuery, PagedList<OrderDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new ListOrdersQuery(portfolioId, status, page ?? 1, pageSize ?? 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }
}
