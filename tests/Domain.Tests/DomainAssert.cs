using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Tests;

internal static class DomainAssert
{
    /// <summary>Asserts that <paramref name="action"/> breaks the rule identified by <paramref name="expected"/>.</summary>
    public static void Violates(DomainError expected, Action action)
    {
        var exception = Assert.Throws<DomainException>(action);
        Assert.Equal(expected.Code, exception.Error.Code);
    }
}
