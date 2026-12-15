using Ledgerline.Domain.Common;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using static Ledgerline.Domain.Tests.TestData;

namespace Ledgerline.Domain.Tests.Orders;

public sealed class OrderTests
{
    [Fact]
    public void Limit_order_requires_a_limit_price()
    {
        DomainAssert.Violates(OrderErrors.LimitPriceRequired, () =>
            Order.Create(PortfolioId.New(), Msft, OrderSide.Buy, OrderType.Limit, Quantity.Of(1), limitPrice: null, Usd(0m), Now));
    }

    [Fact]
    public void Market_order_must_not_carry_a_limit_price()
    {
        DomainAssert.Violates(OrderErrors.LimitPriceNotAllowed, () =>
            Order.Create(PortfolioId.New(), Msft, OrderSide.Buy, OrderType.Market, Quantity.Of(1), Usd(10m), Usd(10m), Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Limit_price_must_be_positive(decimal limit)
    {
        DomainAssert.Violates(OrderErrors.PriceMustBePositive, () =>
            Order.Create(PortfolioId.New(), Msft, OrderSide.Buy, OrderType.Limit, Quantity.Of(1), Usd(limit), Usd(0m), Now));
    }

    [Fact]
    public void Creating_an_order_raises_order_placed()
    {
        var order = NewLimitBuy();

        var placed = Assert.IsType<OrderPlaced>(Assert.Single(order.DomainEvents));
        Assert.Equal(order.Id, placed.OrderId);
        Assert.Equal(OrderStatus.New, order.Status);
    }

    [Fact]
    public void Each_transition_raises_its_event()
    {
        var order = NewLimitBuy();
        order.Accept(Now);
        order.Fill(Usd(99m), Now);

        Assert.Collection(order.DomainEvents,
            e => Assert.IsType<OrderPlaced>(e),
            e => Assert.IsType<OrderAccepted>(e),
            e => Assert.Equal(Usd(99m), Assert.IsType<OrderFilled>(e).Price));
    }

    [Fact]
    public void Cancel_and_reject_raise_their_events()
    {
        var cancelled = NewLimitBuy();
        cancelled.Cancel(Now);
        var rejected = NewLimitBuy();
        rejected.Reject("risk.limit", Now);

        Assert.IsType<OrderCancelled>(cancelled.DomainEvents[^1]);
        Assert.Equal("risk.limit", Assert.IsType<OrderRejected>(rejected.DomainEvents[^1]).ReasonCode);
        Assert.Equal("risk.limit", rejected.RejectionCode);
    }

    [Fact]
    public void Buy_limit_cannot_fill_above_its_limit()
    {
        var order = NewLimitBuy(limit: 100m);
        order.Accept(Now);

        DomainAssert.Violates(OrderErrors.FillPriceBreaksLimit, () => order.Fill(Usd(100.0001m), Now));
        Assert.Equal(OrderStatus.Accepted, order.Status);
    }

    [Fact]
    public void Sell_limit_cannot_fill_below_its_limit()
    {
        var order = NewLimitSell(limit: 100m);
        order.Accept(Now);

        DomainAssert.Violates(OrderErrors.FillPriceBreaksLimit, () => order.Fill(Usd(99.9999m), Now));
    }

    [Fact]
    public void Fill_price_must_be_in_the_order_currency()
    {
        var order = NewLimitBuy();
        order.Accept(Now);

        DomainAssert.Violates(CommonErrors.CurrencyMismatch, () => order.Fill(Money.Of(50m, Currency.Eur), Now));
    }

    [Fact]
    public void Filled_order_records_its_fill_price()
    {
        var order = NewLimitBuy(limit: 100m);
        order.Accept(Now);
        order.Fill(Usd(98.5m), Now);

        Assert.Equal(Usd(98.5m), order.FillPrice);
    }
}
