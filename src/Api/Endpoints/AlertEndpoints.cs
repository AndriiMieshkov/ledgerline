using Ledgerline.Api.Auth;
using Ledgerline.Api.Contracts;
using Ledgerline.Api.Http;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Alerts;
using Ledgerline.Application.Common;

namespace Ledgerline.Api.Endpoints;

internal static class AlertEndpoints
{
    public static RouteGroupBuilder MapAlerts(this RouteGroupBuilder api)
    {
        var alerts = api.MapGroup("/alerts").WithTags("Alerts").RequireAuthorization(Policies.ManageAlerts);

        alerts.MapGet("/", ListAsync)
            .WithName("ListAlerts")
            .WithSummary("The caller's price alerts, newest first.")
            .Produces<IReadOnlyList<PriceAlertDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        alerts.MapPost("/", CreateAsync)
            .RequireRateLimiting(RateLimiting.Alerts)
            .WithName("CreateAlert")
            .WithSummary("Create an alert that triggers once, when the price reaches the target.")
            .Produces<PriceAlertDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        alerts.MapDelete("/{alertId:guid}", DeleteAsync)
            .WithName("DeleteAlert")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return api;
    }

    private static async Task<IResult> ListAsync(
        IQueryHandler<ListPriceAlertsQuery, IReadOnlyList<PriceAlertDto>> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListPriceAlertsQuery(), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }

    private static async Task<IResult> CreateAsync(
        CreateAlertRequest request, ICommandHandler<CreatePriceAlertCommand, PriceAlertDto> handler, CancellationToken cancellationToken)
    {
        var command = new CreatePriceAlertCommand(request.Symbol, request.Direction, request.TargetPrice);
        var result = await handler.HandleAsync(command, cancellationToken);

        // No Location header: alerts are read as a list, not one by one.
        return result.IsSuccess ? TypedResults.Created((string?)null, result.Value) : result.Error!.ToProblem();
    }

    private static async Task<IResult> DeleteAsync(
        Guid alertId, ICommandHandler<DeletePriceAlertCommand, bool> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new DeletePriceAlertCommand(alertId), cancellationToken);
        return result.IsSuccess ? TypedResults.NoContent() : result.Error!.ToProblem();
    }
}
