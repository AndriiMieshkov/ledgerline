using Serilog.Core;
using Serilog.Events;

namespace Ledgerline.Api.Logging;

/// <summary>
/// Masking policy: any log property whose name looks sensitive is replaced by <c>***</c>, at any
/// depth of a destructured object. Applied to every event before it reaches a sink.
/// </summary>
internal sealed class SensitiveDataMasking : ILogEventEnricher
{
    public const string Mask = "***";

    private static readonly string[] SensitiveFragments =
        ["password", "secret", "token", "authorization", "cookie", "apikey", "api_key", "connectionstring", "idempotencykey", "querystring"];

    public static bool IsSensitive(string name) =>
        SensitiveFragments.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase));

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);

        foreach (var (name, value) in logEvent.Properties.ToList())
        {
            var masked = MaskValue(name, value);
            if (!ReferenceEquals(masked, value))
            {
                logEvent.AddOrUpdateProperty(new LogEventProperty(name, masked));
            }
        }
    }

    private static LogEventPropertyValue MaskValue(string name, LogEventPropertyValue value)
    {
        if (IsSensitive(name))
        {
            return new ScalarValue(Mask);
        }

        return value switch
        {
            StructureValue structure when structure.Properties.Any(p => NeedsMasking(p.Name, p.Value)) =>
                new StructureValue(structure.Properties.Select(p => new LogEventProperty(p.Name, MaskValue(p.Name, p.Value))), structure.TypeTag),
            DictionaryValue dictionary when dictionary.Elements.Any(e => NeedsMasking(KeyName(e.Key), e.Value)) =>
                new DictionaryValue(dictionary.Elements.Select(e =>
                    new KeyValuePair<ScalarValue, LogEventPropertyValue>(e.Key, MaskValue(KeyName(e.Key), e.Value)))),
            SequenceValue sequence when sequence.Elements.Any(e => NeedsMasking(string.Empty, e)) =>
                new SequenceValue(sequence.Elements.Select(e => MaskValue(string.Empty, e))),
            _ => value,
        };
    }

    private static bool NeedsMasking(string name, LogEventPropertyValue value) =>
        !ReferenceEquals(MaskValue(name, value), value);

    private static string KeyName(ScalarValue key) => key.Value?.ToString() ?? string.Empty;
}
