using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Infrastructure.Tests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 30, 0, TimeSpan.Zero);

    public static Money Usd(decimal amount) => Money.Of(amount, Currency.Usd);

    public static Portfolio NewPortfolio(decimal cash = 100_000m) =>
        Portfolio.Open($"user-{Guid.NewGuid():N}", "Main", Usd(cash), Usd(50_000m), Now);

    /// <summary>Seeded by the initial migration.</summary>
    public static Task<Instrument> MsftAsync(this LedgerlineDbContext context) =>
        context.Instruments.SingleAsync(i => i.Id == Symbol.Of("MSFT"), TestContext.Current.CancellationToken);

    public static Order BuyMsft(this Portfolio portfolio, Instrument msft, int quantity, decimal? limit = 420m) =>
        portfolio.PlaceOrder(msft, OrderSide.Buy, limit is null ? OrderType.Market : OrderType.Limit,
            Quantity.Of(quantity), limit is null ? null : Usd(limit.Value), Now);
}
