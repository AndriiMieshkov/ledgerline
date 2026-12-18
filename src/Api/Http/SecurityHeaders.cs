namespace Ledgerline.Api.Http;

/// <summary>
/// Headers for every API response. The API serves JSON only, so the content security policy
/// allows nothing to load and nothing to frame it.
/// </summary>
internal sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Cross-Origin-Resource-Policy"] = "same-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            return Task.CompletedTask;
        });

        return next(context);
    }
}

internal static class CorsSetup
{
    public const string AllowedOriginsKey = "Cors:AllowedOrigins";

    /// <summary>
    /// Cross-origin calls only from the configured origins (the Angular dev server). In Compose the
    /// app and the API share one origin behind nginx, so no origin needs to be allowed at all.
    /// Credentials are allowed so the refresh cookie works for those origins; a wildcard never is.
    /// </summary>
    public static IServiceCollection AddCorsAllowlist(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection(AllowedOriginsKey).Get<string[]>() ?? [];
        return services.AddCors(cors => cors.AddDefaultPolicy(policy => policy
            .WithOrigins(origins)
            .AllowCredentials()
            .WithMethods(HttpMethods.Get, HttpMethods.Post)
            .WithHeaders("Authorization", "Content-Type", "Idempotency-Key", CorrelationIdMiddleware.Header, Auth.AuthEndpoints.CsrfHeader)
            .WithExposedHeaders("Location", CorrelationIdMiddleware.Header, Endpoints.OrderEndpoints.ReplayedHeader, "Retry-After")
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));
    }
}
