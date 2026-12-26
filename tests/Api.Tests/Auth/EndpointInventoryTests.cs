using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Ledgerline.Api.Tests.Auth;

/// <summary>
/// Keeps the API inventory honest (OWASP API9): a new endpoint cannot ship without a row in the
/// authorization matrix, and nothing becomes anonymous by accident.
/// </summary>
public sealed partial class EndpointInventoryTests(ApiFactory api)
{
    /// <summary>Endpoints that are public by design; each has its own tests under Auth.</summary>
    private static readonly string[] PublicApiRoutes =
    [
        "POST /api/v1/auth/login",
        "POST /api/v1/auth/refresh",
        "POST /api/v1/auth/logout",
    ];

    /// <summary>Anonymous routes outside the API: health checks for the container runtime (any method, written *).</summary>
    private static readonly string[] PublicPlatformRoutes = ["* /health/live", "* /health/ready"];

    [Fact]
    public void Every_api_endpoint_is_in_the_authorization_matrix_or_public_by_design()
    {
        var covered = Enum.GetValues<AuthorizationMatrixTests.Endpoint>()
            .Select(AuthorizationMatrixTests.Route)
            .Concat(PublicApiRoutes)
            .ToHashSet();

        var mapped = Routes().Where(r => r.Route.Contains(" /api/", StringComparison.Ordinal)).Select(r => r.Route).ToHashSet();

        Assert.Empty(mapped.Except(covered));
        Assert.Empty(covered.Except(mapped));
    }

    [Fact]
    public void Nothing_is_mapped_outside_the_api_except_health_checks_and_the_price_hub()
    {
        var others = Routes()
            .Select(r => r.Route)
            .Where(r => !r.Contains(" /api/", StringComparison.Ordinal) && !r.StartsWith("GET /openapi/", StringComparison.Ordinal))
            .Select(r => r[(r.IndexOf(' ', StringComparison.Ordinal) + 1)..])
            .Distinct();

        Assert.Equal(["/health/live", "/health/ready", "/hubs/prices", "/hubs/prices/negotiate"], others.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Only_sign_in_and_health_endpoints_allow_anonymous_callers()
    {
        var anonymous = Routes()
            .Where(r => r.AllowsAnonymous)
            .Select(r => r.Route)
            // The OpenAPI document is Development-only and carries no data.
            .Where(r => !r.StartsWith("GET /openapi/", StringComparison.Ordinal))
            .ToHashSet();

        Assert.Equal(PublicApiRoutes.Concat(PublicPlatformRoutes).Order(), anonymous.Order());
    }

    [Fact]
    public void Every_api_endpoint_has_a_rate_limit()
    {
        var unlimited = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/", StringComparison.Ordinal))
            .Where(e => e.Metadata.GetMetadata<EnableRateLimitingAttribute>() is null || e.Metadata.GetMetadata<DisableRateLimitingAttribute>() is not null)
            .Select(e => e.RoutePattern.RawText);

        Assert.Empty(unlimited);
    }

    private IEnumerable<(string Route, bool AllowsAnonymous)> Routes()
    {
        var endpoints = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
        foreach (var endpoint in endpoints)
        {
            var path = Parameter().Replace(endpoint.RoutePattern.RawText ?? string.Empty, "{id}").TrimEnd('/');
            var allowsAnonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            foreach (var method in endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["*"])
            {
                yield return ($"{method} {(path.StartsWith('/') ? path : "/" + path)}", allowsAnonymous);
            }
        }
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parameter();
}
