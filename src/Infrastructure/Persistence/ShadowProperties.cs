namespace Ledgerline.Infrastructure.Persistence;

/// <summary>Persistence-only columns the domain model does not know about.</summary>
internal static class ShadowProperties
{
    public const string RowVersion = "RowVersion";
    public const string PortfolioId = "PortfolioId";
}
