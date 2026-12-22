using Ledgerline.Domain.Common;

namespace Ledgerline.Domain.Instruments;

/// <summary>
/// A bounded random walk for simulated prices: each step moves a price up or down by at most a
/// fixed share of itself. Repeatable for a seeded <see cref="Random"/>. Not thread-safe.
/// </summary>
public sealed class PriceWalk
{
    /// <summary>The lowest price a walk reaches, so prices stay positive.</summary>
    public const decimal Floor = 0.01m;

    private readonly decimal _maxMove;
    private readonly Random _random;

    /// <param name="maxMove">The largest step as a share of the price: 0.01 is 1%.</param>
    /// <param name="random">The source of steps. Simulation only, so it need not be cryptographic.</param>
    public PriceWalk(decimal maxMove, Random random)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxMove);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(maxMove, 1m);
        ArgumentNullException.ThrowIfNull(random);

        _maxMove = maxMove;
        _random = random;
    }

    public Money Next(Money price)
    {
        ArgumentNullException.ThrowIfNull(price);

        var direction = ((decimal)_random.NextDouble() * 2m) - 1m;
        return Money.Of(Math.Max(price.Amount * (1m + (direction * _maxMove)), Floor), price.Currency);
    }
}
