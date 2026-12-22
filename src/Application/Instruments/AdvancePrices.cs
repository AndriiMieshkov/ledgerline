using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Instruments;

namespace Ledgerline.Application.Instruments;

/// <summary>One tick of the price simulator: every reference price takes one step of the walk.</summary>
public sealed record AdvancePricesCommand : ICommand<IReadOnlyList<InstrumentDto>>;

internal sealed class AdvancePricesHandler(IInstrumentRepository instruments, PriceWalk walk, IUnitOfWork unitOfWork)
    : ICommandHandler<AdvancePricesCommand, IReadOnlyList<InstrumentDto>>
{
    public async Task<Result<IReadOnlyList<InstrumentDto>>> HandleAsync(AdvancePricesCommand command, CancellationToken cancellationToken)
    {
        var all = await instruments.ListAsync(cancellationToken);
        foreach (var instrument in all)
        {
            instrument.UpdateReferencePrice(walk.Next(instrument.ReferencePrice));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success<IReadOnlyList<InstrumentDto>>([.. all.Select(InstrumentDto.From)]);
    }
}
