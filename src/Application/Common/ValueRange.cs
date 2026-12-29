namespace Ledgerline.Application.Common;

/// <summary>How far back a value chart looks.</summary>
public enum ValueRange
{
    Hour,
    Day,
    Week,
}

public static class ValueRanges
{
    /// <summary>The longest range; older snapshots serve no chart.</summary>
    public static readonly TimeSpan Longest = Length(ValueRange.Week);

    public static TimeSpan Length(this ValueRange range) => range switch
    {
        ValueRange.Hour => TimeSpan.FromHours(1),
        ValueRange.Day => TimeSpan.FromDays(1),
        ValueRange.Week => TimeSpan.FromDays(7),
        _ => throw new ArgumentOutOfRangeException(nameof(range)),
    };

    /// <summary>One point per this many minutes, so every range answers with fewer than 200 points.</summary>
    public static int StepMinutes(this ValueRange range) => range switch
    {
        ValueRange.Hour => 1,
        ValueRange.Day => 10,
        ValueRange.Week => 60,
        _ => throw new ArgumentOutOfRangeException(nameof(range)),
    };
}
