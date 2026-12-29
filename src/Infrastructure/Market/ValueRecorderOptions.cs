using System.ComponentModel.DataAnnotations;

namespace Ledgerline.Infrastructure.Market;

/// <summary>Settings of the job that stores portfolio values for the value chart.</summary>
public sealed class ValueRecorderOptions
{
    public const string SectionName = "ValueRecorder";

    public bool Enabled { get; init; }

    /// <summary>Values are stored per minute, so a shorter interval adds nothing.</summary>
    [Range(60, 3600)]
    public int IntervalSeconds { get; init; } = 60;
}
