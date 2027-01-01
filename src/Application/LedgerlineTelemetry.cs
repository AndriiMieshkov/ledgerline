using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Ledgerline.Application;

/// <summary>
/// The app's own spans and metrics. They use only the .NET diagnostics API; the Api project decides
/// whether anything listens. Tags hold names, counts and error codes, never ids of users or payloads.
/// </summary>
public static class LedgerlineTelemetry
{
    /// <summary>Name of both the activity source and the meter.</summary>
    public const string Name = "Ledgerline";

    public static ActivitySource Source { get; } = new(Name);

    private static readonly Meter Meter = new(Name);

    private static readonly Histogram<double> RequestDuration = Meter.CreateHistogram<double>(
        "ledgerline.request.duration", "s", "Duration of commands and queries, by name and outcome.");

    private static readonly Histogram<double> TickDuration = Meter.CreateHistogram<double>(
        "ledgerline.simulator.tick.duration", "s", "Duration of a price simulator tick, by outcome.");

    public static void RecordRequest(string request, string outcome, TimeSpan elapsed) =>
        RequestDuration.Record(
            elapsed.TotalSeconds,
            new KeyValuePair<string, object?>("ledgerline.request", request),
            new KeyValuePair<string, object?>("ledgerline.outcome", outcome));

    public static void RecordTick(bool succeeded, TimeSpan elapsed) =>
        TickDuration.Record(elapsed.TotalSeconds, new KeyValuePair<string, object?>("ledgerline.outcome", succeeded ? "ok" : "error"));
}
