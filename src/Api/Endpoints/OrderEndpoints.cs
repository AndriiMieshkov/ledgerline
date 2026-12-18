using Ledgerline.Api.Auth;
using Ledgerline.Api.Contracts;
using Ledgerline.Api.Http;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Common;
using Ledgerline.Application.Orders;
using Microsoft.AspNetCore.Mvc;

namespace Ledgerline.Api.Endpoints;

internal static class OrderEndpoints
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotent-Replayed";

    public static RouteGroupBuilder MapOrders(this RouteGroupBuilder api)
    {
        var orders = api.MapGroup("/orders").WithTags("Orders");

        orders.MapPost("/", PlaceAsync)
            .RequireAuthorization(Policies.Trade)
            .RequireRateLimiting(RateLimiting.Orders)
            .WithName("PlaceOrder")
            .WithSummary("Place an order. Retries with the same Idempotency-Key and body return the first response.")
            .Produces<OrderDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        orders.MapGet("/{orderId:guid}", GetAsync)
            .RequireAuthorization(Policies.ReadPortfolios)
            .WithName("GetOrder")
            .Produces<OrderDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        orders.MapPost("/{orderId:guid}/cancel", CancelAsync)
            .RequireAuthorization(Policies.Trade)
            .WithName("CancelOrder")
            .WithSummary("Cancel an open order. Send the version from the last read; a stale version returns 409.")
            .Produces<OrderDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return api;
    }

    private static async Task<IResult> PlaceAsync(
        PlaceOrderRequest request,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
        ICommandHandler<PlaceOrderCommand, OrderDto> handler,
        IdempotencyContext idempotency,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var command = new PlaceOrderCommand(
            request.PortfolioId, request.Symbol, request.Side, request.Type, request.Quantity, request.LimitPrice,
            idempotencyKey ?? string.Empty);

        var result = await handler.HandleAsync(command, cancellationToken);
        if (idempotency.Replayed)
        {
            httpContext.Response.Headers[ReplayedHeader] = "true";
        }

        return result.IsSuccess
            ? TypedResults.Created($"/api/v1/orders/{result.Value.Id}", result.Value)
            : result.Error!.ToProblem();
    }

    private static async Task<IResult> GetAsync(
        Guid orderId, IQueryHandler<GetOrderQuery, OrderDto> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetOrderQuery(orderId), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }

    private static async Task<IResult> CancelAsync(
        Guid orderId, CancelOrderRequest request, ICommandHandler<CancelOrderCommand, OrderDto> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new CancelOrderCommand(orderId, request.Version), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }
}
