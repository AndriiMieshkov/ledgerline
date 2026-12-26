using System.Text.Json.Serialization;
using Ledgerline.Api.Auth;
using Ledgerline.Api.Endpoints;
using Ledgerline.Api.Http;
using Ledgerline.Api.Hubs;
using Ledgerline.Application.Abstractions;

namespace Ledgerline.Api;

internal static class ApiServices
{
    /// <summary>Largest request body accepted; orders are a few hundred bytes.</summary>
    public const long MaxRequestBodyBytes = 32 * 1024;

    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<IRequestCorrelation, HttpRequestCorrelation>();
        services.AddAuth();
        services.AddHubs();
        services.AddApiRateLimiting(configuration);
        services.AddTrustedProxies(configuration);
        services.AddCorsAllowlist(configuration);
        services.AddHsts(hsts =>
        {
            hsts.MaxAge = TimeSpan.FromDays(365);
            hsts.IncludeSubDomains = true;
        });

        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            context.ProblemDetails.Extensions["correlationId"] = context.HttpContext.TraceIdentifier;
            // Framework-generated errors (unknown route, body too large) get a code too, so every
            // error body has one; ours already set a specific code.
            context.ProblemDetails.Extensions.TryAdd("code", $"http.{context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode}");
        });
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
            // An unknown field is a client bug or a probe; refuse it rather than ignore it.
            options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
            // Numbers are numbers: "10" is not a quantity. Also keeps the OpenAPI types exact.
            options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
        });

        services.AddOpenApi("v1", options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "Ledgerline API";
            document.Info.Version = "v1";
            document.Info.Description = "Portfolios and orders. Errors are RFC 9457 problem details with a stable code.";
            return Task.CompletedTask;
        }));

        return services;
    }

    public static IEndpointRouteBuilder MapApiV1(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/v1")
            // Every endpoint is limited; one with a stricter policy of its own overrides this one.
            .RequireRateLimiting(RateLimiting.Default)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .MapAuth()
            .MapPortfolios()
            .MapInstruments()
            .MapOrders()
            .MapAlerts();
        return app;
    }
}
