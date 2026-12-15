using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using static Ledgerline.Domain.Tests.Portfolios.PortfolioFixture;
using static Ledgerline.Domain.Tests.TestData;

namespace Ledgerline.Domain.Tests.Portfolios;

public sealed class PortfolioTests
{
    [Theory]
    [InlineData("", "Main")]
    [InlineData("user-1", "")]
    [InlineData("user-1", "  ")]
    public void Open_requires_an_owner_and_a_name(string owner, string name)
    {
        Assert.Throws<Primitives.DomainException>(() => Portfolio.Open(owner, name, Usd(1m), Usd(1m), Now));
    }

    [Fact]
    public void Open_rejects_negative_cash()
    {
        DomainAssert.Violates(PortfolioErrors.OpeningCashNegative, () => Portfolio.Open("u", "Main", Usd(-1m), Usd(1m), Now));
    }

    [Fact]
    public void Open_rejects_a_position_limit_in_another_currency_or_not_positive()
    {
        DomainAssert.Violates(PortfolioErrors.InvalidPositionLimit,
            () => Portfolio.Open("u", "Main", Usd(1m), Money.Of(1m, Currency.Eur), Now));
        DomainAssert.Violates(PortfolioErrors.InvalidPositionLimit, () => Portfolio.Open("u", "Main", Usd(1m), Usd(0m), Now));
    }

    // Rule: cash check on buy.

    [Fact]
    public void Buy_reserves_the_estimated_cost()
    {
        var portfolio = Funded(cash: 10_000m);

        var order = portfolio.Buy(10, limit: 100m);

        Assert.Equal(Usd(1_000m), order.ReservedAmount);
        Assert.Equal(Usd(1_000m), portfolio.ReservedCash);
        Assert.Equal(Usd(9_000m), portfolio.AvailableCash);
        Assert.Equal(Usd(10_000m), portfolio.Cash);
    }

    [Fact]
    public void Buy_beyond_available_cash_is_rejected_and_reserves_nothing()
    {
        var portfolio = Funded(cash: 999m);

        DomainAssert.Violates(PortfolioErrors.InsufficientCash, () => portfolio.Buy(10, limit: 100m));
        Assert.True(portfolio.ReservedCash.IsZero);
    }

    [Fact]
    public void Two_open_buys_cannot_spend_the_same_cash()
    {
        var portfolio = Funded(cash: 1_500m);
        portfolio.Buy(10, limit: 100m);

        DomainAssert.Violates(PortfolioErrors.InsufficientCash, () => portfolio.Buy(10, limit: 100m));
    }

    [Fact]
    public void Market_buy_is_checked_at_the_reference_price()
    {
        var portfolio = Funded(cash: 999m);

        DomainAssert.Violates(PortfolioErrors.InsufficientCash, () => portfolio.Buy(10, limit: null));
    }

    // Rule: position size limit.

    [Fact]
    public void Buy_that_would_exceed_the_position_limit_is_rejected()
    {
        var portfolio = Funded(cash: 100_000m, maxPositionValue: 5_000m);

        DomainAssert.Violates(PortfolioErrors.PositionLimitExceeded, () => portfolio.Buy(51, limit: 100m));
    }

    [Fact]
    public void Position_limit_counts_shares_already_held()
    {
        var portfolio = Holding(40, price: 100m);

        portfolio.Buy(10, limit: 100m);
        DomainAssert.Violates(PortfolioErrors.PositionLimitExceeded, () => portfolio.Buy(11, limit: 100m));
    }

    // Rule: limit price required for limit orders.

    [Fact]
    public void Limit_order_without_a_price_is_rejected()
    {
        var portfolio = Funded();

        DomainAssert.Violates(OrderErrors.LimitPriceRequired, () =>
            portfolio.PlaceOrder(MicrosoftCorp, OrderSide.Buy, OrderType.Limit, Quantity.Of(1), limitPrice: null, Now));
    }

    // Rule: no sell without holdings.

    [Fact]
    public void Sell_without_holdings_is_rejected()
    {
        DomainAssert.Violates(PortfolioErrors.InsufficientHoldings, () => Funded().Sell(1));
    }

    [Fact]
    public void Sell_more_than_held_is_rejected()
    {
        DomainAssert.Violates(PortfolioErrors.InsufficientHoldings, () => Holding(5).Sell(6));
    }

    [Fact]
    public void Shares_reserved_by_an_open_sell_cannot_be_sold_twice()
    {
        var portfolio = Holding(10);
        portfolio.Sell(6);

        Assert.Equal(4, Assert.Single(portfolio.Positions).AvailableQuantity);
        DomainAssert.Violates(PortfolioErrors.InsufficientHoldings, () => portfolio.Sell(5));
    }

    // Fills.

    [Fact]
    public void Filled_buy_debits_the_actual_cost_and_releases_the_reservation()
    {
        var portfolio = Funded(cash: 10_000m);
        var order = portfolio.Buy(10, limit: 100m);

        portfolio.AcceptAndFill(order, price: 95m);

        Assert.Equal(Usd(9_050m), portfolio.Cash);
        Assert.True(portfolio.ReservedCash.IsZero);
        var position = Assert.Single(portfolio.Positions);
        Assert.Equal(10, position.Quantity);
        Assert.Equal(Usd(95m), position.AverageCost);
    }

    [Fact]
    public void Second_buy_fill_averages_the_cost()
    {
        var portfolio = Holding(10, price: 100m);

        portfolio.AcceptAndFill(portfolio.Buy(30, limit: 120m), price: 120m);

        var position = Assert.Single(portfolio.Positions);
        Assert.Equal(40, position.Quantity);
        Assert.Equal(Usd(115m), position.AverageCost);
    }

    [Fact]
    public void Filled_sell_credits_proceeds_and_reduces_the_position()
    {
        var portfolio = Holding(10, price: 100m);
        var cashBefore = portfolio.Cash;

        portfolio.AcceptAndFill(portfolio.Sell(4, limit: 110m), price: 111m);

        Assert.Equal(cashBefore + Usd(444m), portfolio.Cash);
        var position = Assert.Single(portfolio.Positions);
        Assert.Equal(6, position.Quantity);
        Assert.Equal(0, position.ReservedQuantity);
        Assert.Equal(Usd(100m), position.AverageCost);
    }

    [Fact]
    public void Selling_everything_closes_the_position()
    {
        var portfolio = Holding(10);

        portfolio.AcceptAndFill(portfolio.Sell(10), price: 100m);

        Assert.Empty(portfolio.Positions);
    }

    [Fact]
    public void Market_buy_filled_above_available_cash_is_rejected()
    {
        var portfolio = Funded(cash: 1_000m);
        var order = portfolio.Buy(10, limit: null); // reserves 10 x 100 reference price
        order.Accept(Now);

        DomainAssert.Violates(PortfolioErrors.InsufficientCash, () => portfolio.FillOrder(order, Usd(100.01m), Now));
        Assert.Equal(OrderStatus.Accepted, order.Status);
        Assert.Equal(Usd(1_000m), portfolio.Cash);
    }

    // Cancel and reject.

    [Fact]
    public void Cancelling_a_buy_releases_its_cash()
    {
        var portfolio = Funded();
        var order = portfolio.Buy(10);

        portfolio.CancelOrder(order, Now);

        Assert.True(portfolio.ReservedCash.IsZero);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public void Rejecting_a_sell_releases_its_shares()
    {
        var portfolio = Holding(10);
        var order = portfolio.Sell(10);

        portfolio.RejectOrder(order, "risk.manual_review", Now);

        Assert.Equal(10, Assert.Single(portfolio.Positions).AvailableQuantity);
        Assert.Equal(OrderStatus.Rejected, order.Status);
    }

    [Fact]
    public void Cancelling_a_filled_order_changes_nothing()
    {
        var portfolio = Holding(10);
        var order = portfolio.Sell(5);
        portfolio.AcceptAndFill(order, 100m);
        var cash = portfolio.Cash;

        DomainAssert.Violates(OrderErrors.InvalidTransition(OrderStatus.Filled, "Cancel"), () => portfolio.CancelOrder(order, Now));
        Assert.Equal(cash, portfolio.Cash);
        Assert.Equal(5, Assert.Single(portfolio.Positions).AvailableQuantity);
    }

    // Guards.

    [Fact]
    public void Orders_of_another_portfolio_are_refused()
    {
        var order = Funded().Buy(1);

        DomainAssert.Violates(PortfolioErrors.OrderNotInPortfolio, () => Funded().CancelOrder(order, Now));
    }

    [Fact]
    public void Instrument_in_another_currency_is_refused()
    {
        var sap = Instrument.Create(Symbol.Of("SAP"), "SAP SE", Money.Of(200m, Currency.Eur));

        DomainAssert.Violates(PortfolioErrors.InstrumentCurrencyMismatch, () =>
            Funded().PlaceOrder(sap, OrderSide.Buy, OrderType.Market, Quantity.Of(1), null, Now));
    }
}
