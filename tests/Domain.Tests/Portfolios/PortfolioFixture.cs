using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using static Ledgerline.Domain.Tests.TestData;

namespace Ledgerline.Domain.Tests.Portfolios;

internal static class PortfolioFixture
{
    public static readonly Instrument MicrosoftCorp = Instrument.Create(Msft, "Microsoft Corp.", Usd(100m));

    public static Portfolio Funded(decimal cash = 10_000m, decimal maxPositionValue = 5_000m) =>
        Portfolio.Open("user-1", "Main", Usd(cash), Usd(maxPositionValue), Now);

    public static Order Buy(this Portfolio portfolio, int quantity, decimal? limit = 100m) =>
        portfolio.PlaceOrder(MicrosoftCorp, OrderSide.Buy, limit is null ? OrderType.Market : OrderType.Limit,
            Quantity.Of(quantity), limit is null ? null : Usd(limit.Value), Now);

    public static Order Sell(this Portfolio portfolio, int quantity, decimal limit = 100m) =>
        portfolio.PlaceOrder(MicrosoftCorp, OrderSide.Sell, OrderType.Limit, Quantity.Of(quantity), Usd(limit), Now);

    public static void AcceptAndFill(this Portfolio portfolio, Order order, decimal price)
    {
        order.Accept(Now);
        portfolio.FillOrder(order, Usd(price), Now);
    }

    /// <summary>A portfolio that already holds <paramref name="quantity"/> MSFT bought at <paramref name="price"/>.</summary>
    public static Portfolio Holding(int quantity, decimal price = 100m)
    {
        var portfolio = Funded();
        portfolio.AcceptAndFill(portfolio.Buy(quantity, limit: price), price);
        return portfolio;
    }
}
