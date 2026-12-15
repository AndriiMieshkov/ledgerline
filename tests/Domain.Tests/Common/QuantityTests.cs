using Ledgerline.Domain.Common;

namespace Ledgerline.Domain.Tests.Common;

public sealed class QuantityTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(Quantity.MaxValue)]
    public void Of_accepts_positive_whole_numbers(int value)
    {
        Assert.Equal(value, Quantity.Of(value).Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(Quantity.MaxValue + 1)]
    public void Of_rejects_zero_negative_and_too_large(int value)
    {
        DomainAssert.Violates(CommonErrors.InvalidQuantity, () => Quantity.Of(value));
    }
}
