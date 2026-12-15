using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using static Ledgerline.Domain.Tests.TestData;

namespace Ledgerline.Domain.Tests.Instruments;

public sealed class InstrumentTests
{
    [Fact]
    public void Create_takes_its_currency_from_the_reference_price()
    {
        var instrument = Instrument.Create(Msft, "Microsoft Corp.", Usd(420m));

        Assert.Equal(Currency.Usd, instrument.Currency);
        Assert.Equal(Usd(420m), instrument.ReferencePrice);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_requires_a_name(string name)
    {
        DomainAssert.Violates(InstrumentErrors.InvalidName, () => Instrument.Create(Msft, name, Usd(1m)));
    }

    [Fact]
    public void Reference_price_must_stay_positive_and_in_the_instrument_currency()
    {
        var instrument = Instrument.Create(Msft, "Microsoft Corp.", Usd(420m));

        DomainAssert.Violates(InstrumentErrors.InvalidReferencePrice, () => instrument.UpdateReferencePrice(Usd(0m)));
        DomainAssert.Violates(CommonErrors.CurrencyMismatch, () => instrument.UpdateReferencePrice(Money.Of(1m, Currency.Eur)));

        instrument.UpdateReferencePrice(Usd(421.5m));
        Assert.Equal(Usd(421.5m), instrument.ReferencePrice);
    }
}
