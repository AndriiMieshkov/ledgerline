using Ledgerline.Domain.Alerts;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;

namespace Ledgerline.Domain.Tests.Alerts;

public sealed class PriceAlertTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Msft = Instrument.Create(Symbol.Of("MSFT"), "Microsoft Corp.", Usd(420m));

    [Theory]
    [InlineData(AlertDirection.Above, 429.9999, false)]
    [InlineData(AlertDirection.Above, 430, true)]
    [InlineData(AlertDirection.Above, 431, true)]
    [InlineData(AlertDirection.Below, 410.0001, false)]
    [InlineData(AlertDirection.Below, 410, true)]
    [InlineData(AlertDirection.Below, 409, true)]
    public void It_triggers_when_the_price_reaches_the_target(AlertDirection direction, double price, bool expected)
    {
        var alert = PriceAlert.Create("user", Msft, direction, direction == AlertDirection.Above ? 430m : 410m, Now);

        Assert.Equal(expected, alert.TryTrigger(Usd((decimal)price), Now.AddMinutes(1)));

        Assert.Equal(!expected, alert.IsActive);
        Assert.Equal(expected ? Now.AddMinutes(1) : null, alert.TriggeredAt);
        Assert.Equal(expected ? Usd((decimal)price) : null, alert.TriggeredPrice);
    }

    [Fact]
    public void It_triggers_only_once_and_keeps_the_first_price()
    {
        var alert = PriceAlert.Create("user", Msft, AlertDirection.Above, 430m, Now);
        Assert.True(alert.TryTrigger(Usd(430m), Now));

        Assert.False(alert.TryTrigger(Usd(500m), Now.AddHours(1)));

        Assert.Equal((Usd(430m), Now), (alert.TriggeredPrice, alert.TriggeredAt));
    }

    [Theory]
    [InlineData(AlertDirection.Above, 420)]
    [InlineData(AlertDirection.Above, 400)]
    [InlineData(AlertDirection.Below, 420)]
    [InlineData(AlertDirection.Below, 440)]
    public void It_cannot_start_at_a_level_the_price_has_already_reached(AlertDirection direction, int target) =>
        DomainAssert.Violates(PriceAlertErrors.AlreadyReached, () => PriceAlert.Create("user", Msft, direction, target, Now));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.00001)] // rounds to zero
    public void Its_price_must_be_positive(double target) =>
        DomainAssert.Violates(PriceAlertErrors.PriceMustBePositive, () => PriceAlert.Create("user", Msft, AlertDirection.Below, (decimal)target, Now));

    [Fact]
    public void It_needs_an_owner() =>
        DomainAssert.Violates(PriceAlertErrors.InvalidOwner, () => PriceAlert.Create(" ", Msft, AlertDirection.Above, 430m, Now));

    private static Money Usd(decimal amount) => Money.Of(amount, Currency.Usd);
}
