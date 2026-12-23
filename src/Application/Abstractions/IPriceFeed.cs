using Ledgerline.Application.Common;

namespace Ledgerline.Application.Abstractions;

/// <summary>The current price of one instrument.</summary>
public sealed record PriceDto(string Symbol, MoneyDto Price);

/// <summary>Every price after one tick. Public market data only, never anything about a user.</summary>
public sealed record PriceTick(DateTimeOffset At, IReadOnlyList<PriceDto> Prices);

/// <summary>Pushes new prices to connected clients. Best effort: a client that misses a tick gets the next one.</summary>
public interface IPriceFeed
{
    Task PublishAsync(PriceTick tick, CancellationToken cancellationToken);
}
