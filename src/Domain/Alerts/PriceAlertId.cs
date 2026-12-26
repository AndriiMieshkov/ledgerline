namespace Ledgerline.Domain.Alerts;

public readonly record struct PriceAlertId(Guid Value)
{
    public static PriceAlertId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
