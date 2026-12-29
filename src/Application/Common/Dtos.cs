using Ledgerline.Domain.Alerts;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;

namespace Ledgerline.Application.Common;

public sealed record MoneyDto(decimal Amount, string Currency)
{
    public static MoneyDto From(Money money)
    {
        ArgumentNullException.ThrowIfNull(money);
        return new MoneyDto(money.Amount, money.Currency.Code);
    }
}

/// <summary>A holding. <see cref="MarketPrice"/> is the instrument's current reference price, so clients can value it.</summary>
public sealed record PositionDto(
    string Symbol, int Quantity, int ReservedQuantity, int AvailableQuantity, MoneyDto AverageCost, MoneyDto MarketPrice);

public sealed record InstrumentDto(string Symbol, string Name, MoneyDto ReferencePrice)
{
    public static InstrumentDto From(Instrument instrument)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        return new InstrumentDto(instrument.Symbol.Value, instrument.Name, MoneyDto.From(instrument.ReferencePrice));
    }
}

public sealed record PortfolioDto(
    Guid Id,
    string Name,
    string Currency,
    MoneyDto Cash,
    MoneyDto ReservedCash,
    MoneyDto AvailableCash,
    MoneyDto MaxPositionValue,
    IReadOnlyList<PositionDto> Positions)
{
    /// <summary>Maps a portfolio; <paramref name="marketPrices"/> holds current reference prices by symbol (a position without one is valued at its average cost).</summary>
    public static PortfolioDto From(Portfolio portfolio, IReadOnlyDictionary<Symbol, Money> marketPrices)
    {
        ArgumentNullException.ThrowIfNull(portfolio);
        ArgumentNullException.ThrowIfNull(marketPrices);
        return new PortfolioDto(
            portfolio.Id.Value,
            portfolio.Name,
            portfolio.Currency.Code,
            MoneyDto.From(portfolio.Cash),
            MoneyDto.From(portfolio.ReservedCash),
            MoneyDto.From(portfolio.AvailableCash),
            MoneyDto.From(portfolio.MaxPositionValue),
            [.. portfolio.Positions
                .OrderBy(p => p.Symbol.Value, StringComparer.Ordinal)
                .Select(p => new PositionDto(
                    p.Symbol.Value,
                    p.Quantity,
                    p.ReservedQuantity,
                    p.AvailableQuantity,
                    MoneyDto.From(p.AverageCost),
                    MoneyDto.From(marketPrices.GetValueOrDefault(p.Symbol, p.AverageCost))))]);
    }
}

/// <summary>What a portfolio was worth at one moment, in the portfolio's currency.</summary>
public sealed record ValuePointDto(DateTimeOffset At, decimal Value);

/// <summary>Portfolio values since <c>from</c>, oldest first and at most one per <c>stepMinutes</c>.</summary>
public sealed record ValueHistoryDto(ValueRange Range, DateTimeOffset From, int StepMinutes, IReadOnlyList<ValuePointDto> Points);

/// <summary>An order as clients see it. <see cref="Version"/> must be sent back to change the order.</summary>
public sealed record OrderDto(
    Guid Id,
    Guid PortfolioId,
    string Symbol,
    OrderSide Side,
    OrderType Type,
    int Quantity,
    MoneyDto? LimitPrice,
    MoneyDto? FillPrice,
    OrderStatus Status,
    string? RejectionCode,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string Version)
{
    public static OrderDto From(Order order, byte[] version)
    {
        ArgumentNullException.ThrowIfNull(order);
        return new OrderDto(
            order.Id.Value,
            order.PortfolioId.Value,
            order.Symbol.Value,
            order.Side,
            order.Type,
            order.Quantity.Value,
            order.LimitPrice is null ? null : MoneyDto.From(order.LimitPrice),
            order.FillPrice is null ? null : MoneyDto.From(order.FillPrice),
            order.Status,
            order.RejectionCode,
            order.CreatedAt,
            order.UpdatedAt,
            Versions.Encode(version));
    }
}

/// <summary>A price alert. <see cref="TriggeredAt"/> and <see cref="TriggeredPrice"/> are null while it is active.</summary>
public sealed record PriceAlertDto(
    Guid Id,
    string Symbol,
    AlertDirection Direction,
    MoneyDto TargetPrice,
    DateTimeOffset CreatedAt,
    DateTimeOffset? TriggeredAt,
    MoneyDto? TriggeredPrice)
{
    public static PriceAlertDto From(PriceAlert alert)
    {
        ArgumentNullException.ThrowIfNull(alert);
        return new PriceAlertDto(
            alert.Id.Value,
            alert.Symbol.Value,
            alert.Direction,
            MoneyDto.From(alert.TargetPrice),
            alert.CreatedAt,
            alert.TriggeredAt,
            alert.TriggeredPrice is null ? null : MoneyDto.From(alert.TriggeredPrice));
    }
}

public sealed record PagedList<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

/// <summary>Row versions travel as base64 strings.</summary>
public static class Versions
{
    public const int Length = 8;

    public static string Encode(byte[] version) => Convert.ToBase64String(version);

    public static byte[]? TryDecode(string? value)
    {
        var buffer = new byte[Length];
        return value is not null && Convert.TryFromBase64String(value, buffer, out var written) && written == Length
            ? buffer
            : null;
    }
}
