using Ledgerline.Domain.Common;

namespace Ledgerline.Domain.Tests.Common;

public sealed class SymbolTests
{
    [Theory]
    [InlineData("msft", "MSFT")]
    [InlineData(" BRK.B ", "BRK.B")]
    [InlineData("RDS-A", "RDS-A")]
    public void Of_normalises_valid_tickers(string input, string expected)
    {
        Assert.Equal(expected, Symbol.Of(input).Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1ABC")]
    [InlineData("ABCDEFGHIJKLM")]
    [InlineData("MS FT")]
    [InlineData("MSFT;--")]
    [InlineData(null)]
    public void Of_rejects_invalid_tickers(string? input)
    {
        DomainAssert.Violates(CommonErrors.InvalidSymbol, () => Symbol.Of(input!));
    }
}
