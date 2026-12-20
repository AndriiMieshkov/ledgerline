using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using static Ledgerline.Domain.Tests.Portfolios.PortfolioFixture;
using static Ledgerline.Domain.Tests.TestData;

namespace Ledgerline.Domain.Tests.Orders;

/// <summary>Paper execution: marketable orders fill at once at the reference price (MSFT = 100).</summary>
public sealed class PaperExecutionTests
{
    [Fact]
    public void Market_buy_fills_at_the_reference_price_and_opens_a_position()
    {
        var portfolio = Funded(cash: 10_000m);
        var order = portfolio.Buy(10, limit: null);
        order.Accept(Now);

        var filled = PaperExecution.TryFill(portfolio, order, MicrosoftCorp, Now);

        Assert.True(filled);
        Assert.Equal(OrderStatus.Filled, order.Status);
        Assert.Equal(Usd(100m), order.FillPrice);
        Assert.Equal(Usd(9_000m), portfolio.Cash);
        Assert.Equal(Usd(0m), portfolio.ReservedCash);
        var position = Assert.Single(portfolio.Positions);
        Assert.Equal((10, Usd(100m)), (position.Quantity, position.AverageCost));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(120)]
    public void Buy_limit_at_or_above_the_reference_fills_at_the_reference_price(decimal limit)
    {
        var portfolio = Funded(cash: 10_000m);
        var order = portfolio.Buy(10, limit);
        order.Accept(Now);

        Assert.True(PaperExecution.TryFill(portfolio, order, MicrosoftCorp, Now));

        Assert.Equal(Usd(100m), order.FillPrice);
        Assert.Equal(Usd(9_000m), portfolio.Cash);
        Assert.Equal(Usd(0m), portfolio.ReservedCash);
    }

    [Fact]
    public void Buy_limit_below_the_reference_stays_accepted_with_cash_reserved()
    {
        var portfolio = Funded(cash: 10_000m);
        var order = portfolio.Buy(10, limit: 99.99m);
        order.Accept(Now);

        Assert.False(PaperExecution.TryFill(portfolio, order, MicrosoftCorp, Now));

        Assert.Equal(OrderStatus.Accepted, order.Status);
        Assert.Equal(Usd(999.90m), portfolio.ReservedCash);
        Assert.Empty(portfolio.Positions);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(80)]
    public void Sell_limit_at_or_below_the_reference_fills_at_the_reference_price(decimal limit)
    {
        var portfolio = Holding(10, price: 90m);
        var order = portfolio.Sell(4, limit);
        order.Accept(Now);

        Assert.True(PaperExecution.TryFill(portfolio, order, MicrosoftCorp, Now));

        Assert.Equal(Usd(100m), order.FillPrice);
        var position = Assert.Single(portfolio.Positions);
        Assert.Equal((6, 0), (position.Quantity, position.ReservedQuantity));
        Assert.Equal(Usd(10_000m - 900m + 400m), portfolio.Cash);
    }

    [Fact]
    public void Sell_limit_above_the_reference_stays_accepted_with_shares_reserved()
    {
        var portfolio = Holding(10, price: 90m);
        var order = portfolio.Sell(4, limit: 100.01m);
        order.Accept(Now);

        Assert.False(PaperExecution.TryFill(portfolio, order, MicrosoftCorp, Now));

        Assert.Equal(OrderStatus.Accepted, order.Status);
        Assert.Equal(4, Assert.Single(portfolio.Positions).ReservedQuantity);
    }

    [Fact]
    public void Market_sell_of_the_whole_position_closes_it()
    {
        var portfolio = Holding(10, price: 90m);
        var order = portfolio.PlaceOrder(MicrosoftCorp, OrderSide.Sell, OrderType.Market, Quantity.Of(10), null, Now);
        order.Accept(Now);

        Assert.True(PaperExecution.TryFill(portfolio, order, MicrosoftCorp, Now));

        Assert.Empty(portfolio.Positions);
        Assert.Equal(Usd(10_100m), portfolio.Cash);
    }

    [Fact]
    public void An_order_that_is_not_accepted_yet_is_not_filled()
    {
        var portfolio = Funded();
        var order = portfolio.Buy(1, limit: null);

        var exception = Assert.Throws<Primitives.DomainException>(() => PaperExecution.TryFill(portfolio, order, MicrosoftCorp, Now));
        Assert.Equal(OrderErrors.InvalidTransitionCode, exception.Error.Code);
    }

    [Fact]
    public void The_instrument_must_be_the_one_the_order_trades()
    {
        var portfolio = Funded();
        var order = portfolio.Buy(1, limit: null);
        order.Accept(Now);
        var other = Instrument.Create(Symbol.Of("AAPL"), "Apple Inc.", Usd(100m));

        Assert.Throws<ArgumentException>(() => PaperExecution.TryFill(portfolio, order, other, Now));
    }
}
