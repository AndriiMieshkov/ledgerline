using Ledgerline.Application;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Ledgerline.Api;

/// <summary>
/// Sends traces and metrics over OTLP when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is set; otherwise nothing
/// is collected. The other standard <c>OTEL_*</c> settings (protocol, headers, sampler) work as well.
/// Spans carry no query strings, SQL parameter values or exception details.
/// </summary>
internal static class Telemetry
{
    public const string EndpointSetting = "OTEL_EXPORTER_OTLP_ENDPOINT";

    public static IServiceCollection AddTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration[EndpointSetting]))
        {
            return services;
        }

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(configuration["OTEL_SERVICE_NAME"] is { Length: > 0 } name ? name : "ledgerline-api"))
            .WithTracing(tracing => tracing
                .AddSource(LedgerlineTelemetry.Name)
                .AddAspNetCoreInstrumentation(http => http.Filter = IsTraced)
                .AddSqlClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddMeter(LedgerlineTelemetry.Name, "System.Runtime")
                .AddAspNetCoreInstrumentation())
            .UseOtlpExporter();
        return services;
    }

    /// <summary>
    /// Health probes are noise. A hub connection is one request that lasts minutes and has the access
    /// token in its URL, so it is left out altogether.
    /// </summary>
    private static bool IsTraced(HttpContext context) =>
        !context.Request.Path.StartsWithSegments("/health") && !context.Request.Path.StartsWithSegments("/hubs");
}
