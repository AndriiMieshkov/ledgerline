using System.ComponentModel.DataAnnotations;

namespace Ledgerline.Infrastructure.Market;

/// <summary>Settings of the simulated market. There is no real price feed in a paper-trading app.</summary>
public sealed class PriceSimulatorOptions
{
    public const string SectionName = "PriceSimulator";

    /// <summary>Off means prices stay where they are. Run it in one API instance only.</summary>
    public bool Enabled { get; init; }

    [Range(1, 3600)]
    public int IntervalSeconds { get; init; } = 2;

    /// <summary>The largest move per tick, in percent of the price.</summary>
    [Range(0.001, 50)]
    public decimal MaxMovePercent { get; init; } = 0.05m;

    /// <summary>Set to repeat the same price path; empty for a different one on every start.</summary>
    public int? Seed { get; init; }
}
