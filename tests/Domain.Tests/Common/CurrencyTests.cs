using Ledgerline.Domain.Common;

namespace Ledgerline.Domain.Tests.Common;

public sealed class CurrencyTests
{
    [Theory]
    [InlineData("usd", "USD")]
    [InlineData(" eur ", "EUR")]
    public void Of_normalises_to_upper_case(string input, string expected)
    {
        Assert.Equal(expected, Currency.Of(input).Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("US")]
    [InlineData("USDT")]
    [InlineData("U5D")]
    [InlineData(null)]
    public void Of_rejects_anything_but_three_letters(string? input)
    {
        DomainAssert.Violates(CommonErrors.InvalidCurrency, () => Currency.Of(input!));
    }
}
