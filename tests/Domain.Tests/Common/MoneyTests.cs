using Ledgerline.Domain.Common;

namespace Ledgerline.Domain.Tests.Common;

public sealed class MoneyTests
{
    private static readonly Currency Usd = Currency.Usd;

    [Theory]
    [InlineData("10.00005", "10.0000")] // half to even: down to the even digit
    [InlineData("10.00015", "10.0002")] // half to even: up to the even digit
    [InlineData("-10.00015", "-10.0002")]
    [InlineData("0.12344", "0.1234")]
    public void Of_rounds_half_to_even_at_four_places(string input, string expected)
    {
        var money = Money.Of(decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture), Usd);

        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), money.Amount);
    }

    [Fact]
    public void Of_rejects_amounts_beyond_the_column_range()
    {
        DomainAssert.Violates(CommonErrors.AmountOutOfRange, () => Money.Of(Money.MaxAmount + 1m, Usd));
    }

    [Fact]
    public void Arithmetic_in_one_currency_is_exact()
    {
        var total = Money.Of(0.1m, Usd) + Money.Of(0.2m, Usd);

        Assert.Equal(Money.Of(0.3m, Usd), total);
    }

    [Fact]
    public void Multiplying_by_quantity_scales_the_amount()
    {
        Assert.Equal(Money.Of(301.5m, Usd), Money.Of(100.5m, Usd) * Quantity.Of(3));
    }

    [Fact]
    public void Combining_different_currencies_is_rejected()
    {
        var usd = Money.Of(1m, Usd);
        var eur = Money.Of(1m, Currency.Eur);

        DomainAssert.Violates(CommonErrors.CurrencyMismatch, () => _ = usd + eur);
        DomainAssert.Violates(CommonErrors.CurrencyMismatch, () => _ = usd > eur);
    }

    [Fact]
    public void Equal_amounts_and_currencies_are_equal_values()
    {
        Assert.Equal(Money.Of(5m, Usd), Money.Of(5.00000m, Usd));
        Assert.NotEqual(Money.Of(5m, Usd), Money.Of(5m, Currency.Eur));
    }
}
