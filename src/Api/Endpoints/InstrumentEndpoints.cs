using Ledgerline.Api.Auth;
using Ledgerline.Api.Http;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Common;
using Ledgerline.Application.Instruments;

namespace Ledgerline.Api.Endpoints;

internal static class InstrumentEndpoints
{
    public static RouteGroupBuilder MapInstruments(this RouteGroupBuilder api)
    {
        api.MapGroup("/instruments").WithTags("Instruments").RequireAuthorization(Policies.ReadPortfolios)
            .MapGet("/", ListAsync)
            .WithName("ListInstruments")
            .WithSummary("Tradable instruments with their reference prices.")
            .Produces<IReadOnlyList<InstrumentDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return api;
    }

    private static async Task<IResult> ListAsync(
        IQueryHandler<ListInstrumentsQuery, IReadOnlyList<InstrumentDto>> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListInstrumentsQuery(), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }
}
