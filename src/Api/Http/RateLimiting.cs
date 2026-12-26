using System.Globalization;
using System.Threading.RateLimiting;
using Ledgerline.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Ledgerline.Api.Http;

public sealed class RateLimitSettings
{
    public const string SectionName = "RateLimits";

    /// <summary>Per user: every endpoint without a stricter limit, mostly reads. The app needs a few a second at its busiest.</summary>
    public BucketLimit Default { get; init; } = new() { Burst = 100, PerSecond = 5 };

    /// <summary>Per client IP: slows password guessing across accounts (lockout covers a single account).</summary>
    public WindowLimit Login { get; init; } = new() { PermitLimit = 5, WindowSeconds = 60 };

    /// <summary>Per client IP: several tabs refresh, so looser than login.</summary>
    public WindowLimit Refresh { get; init; } = new() { PermitLimit = 30, WindowSeconds = 60 };

    /// <summary>Per user: the strictest, since every order reserves cash and writes to the database.</summary>
    public WindowLimit Orders { get; init; } = new() { PermitLimit = 10, WindowSeconds = 60 };

    /// <summary>Per user: creating alerts, on top of the cap on how many one user may keep.</summary>
    public WindowLimit Alerts { get; init; } = new() { PermitLimit = 10, WindowSeconds = 60 };

    /// <summary>Live price connections one user may hold open at once: a few tabs and devices.</summary>
    public int OpenStreams { get; init; } = 10;
}

public sealed class WindowLimit
{
    public int PermitLimit { get; init; }

    public int WindowSeconds { get; init; }
}

/// <summary>Allows short bursts, such as several tabs loading at once, but only a modest steady rate.</summary>
public sealed class BucketLimit
{
    public int Burst { get; init; }

    public int PerSecond { get; init; }
}

internal static class RateLimiting
{
    public const string Default = "default";
    public const string Login = "login";
    public const string Refresh = "refresh";
    public const string Orders = "orders";
    public const string Alerts = "alerts";
    public const string Streams = "streams";

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RateLimitSettings>(configuration.GetSection(RateLimitSettings.SectionName));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteRejectionAsync;

            options.AddPolicy(Default, http => RateLimitPartition.GetTokenBucketLimiter(UserOrIp(http), _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = Settings(http).Default.Burst,
                TokensPerPeriod = Settings(http).Default.PerSecond,
                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                QueueLimit = 0,
            }));
            options.AddPolicy(Login, http => Window(http, s => s.Login, ClientIp(http)));
            options.AddPolicy(Refresh, http => Window(http, s => s.Refresh, ClientIp(http)));
            options.AddPolicy(Orders, http => Window(http, s => s.Orders, UserOrIp(http)));
            options.AddPolicy(Alerts, http => Window(http, s => s.Alerts, UserOrIp(http)));
            // A WebSocket is one request that lasts as long as the connection, so this counts open ones.
            options.AddPolicy(Streams, http => RateLimitPartition.GetConcurrencyLimiter(UserOrIp(http), _ => new ConcurrencyLimiterOptions
            {
                PermitLimit = Settings(http).OpenStreams,
                QueueLimit = 0,
            }));
        });

        return services;
    }

    private static RateLimitPartition<string> Window(HttpContext http, Func<RateLimitSettings, WindowLimit> pick, string key)
    {
        var limit = pick(Settings(http));
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit.PermitLimit,
            Window = TimeSpan.FromSeconds(limit.WindowSeconds),
            QueueLimit = 0,
        });
    }

    private static RateLimitSettings Settings(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptionsMonitor<RateLimitSettings>>().CurrentValue;

    private static string UserOrIp(HttpContext http) =>
        http.User.FindFirst(AccessTokenIssuer.SubjectClaim)?.Value ?? ClientIp(http);

    /// <summary>The client address after trusted forwarded headers were applied (see UseForwardedHeaders).</summary>
    private static string ClientIp(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many requests. Try again later.",
                Extensions = { ["code"] = "rate_limited" },
            },
        });
    }
}
