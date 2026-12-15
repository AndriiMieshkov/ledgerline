namespace Ledgerline.Domain.Portfolios;

public readonly record struct PortfolioId(Guid Value)
{
    public static PortfolioId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
