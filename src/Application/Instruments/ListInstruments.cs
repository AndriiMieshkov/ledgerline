using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;

namespace Ledgerline.Application.Instruments;

/// <summary>Tradable instruments with their reference prices, for the order ticket.</summary>
public sealed record ListInstrumentsQuery : IQuery<IReadOnlyList<InstrumentDto>>;

internal sealed class ListInstrumentsHandler(IInstrumentQueries queries)
    : IQueryHandler<ListInstrumentsQuery, IReadOnlyList<InstrumentDto>>
{
    public async Task<Result<IReadOnlyList<InstrumentDto>>> HandleAsync(ListInstrumentsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await queries.ListAsync(cancellationToken));
}
