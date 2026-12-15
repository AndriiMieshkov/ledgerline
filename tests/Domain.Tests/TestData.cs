using Ledgerline.Domain.Common;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;

namespace Ledgerline.Domain.Tests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 30, 0, TimeSpan.Zero);

    public static readonly Symbol Msft = Symbol.Of("MSFT");

    public static Money Usd(decimal amount) => Money.Of(amount, Currency.Usd);

    public static Order NewLimitBuy(decimal limit = 100m, int quantity = 10) =>
        Order.Create(PortfolioId.New(), Msft, OrderSide.Buy, OrderType.Limit, Quantity.Of(quantity), Usd(limit),
            reservedAmount: Usd(limit * quantity), Now);

    public static Order NewLimitSell(decimal limit = 100m, int quantity = 10) =>
        Order.Create(PortfolioId.New(), Msft, OrderSide.Sell, OrderType.Limit, Quantity.Of(quantity), Usd(limit),
            reservedAmount: Usd(0m), Now);
}
