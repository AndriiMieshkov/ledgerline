using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Instruments;

public static class InstrumentErrors
{
    public static readonly DomainError InvalidName =
        new("instrument.invalid_name", $"Instrument name is required and must be at most {Instrument.MaxNameLength} characters.");

    public static readonly DomainError InvalidReferencePrice =
        new("instrument.invalid_reference_price", "Reference price must be greater than zero.");
}
