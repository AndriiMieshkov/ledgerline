using Ledgerline.Api.Hubs;
using Ledgerline.Application.Abstractions;
using Ledgerline.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Ledgerline.Api.Auth;

/// <summary>Named authorization policies (Strategy): endpoints say what they need, not how it is checked.</summary>
internal static class Policies
{
    /// <summary>Read portfolios and orders. Ownership is enforced per resource in the use cases.</summary>
    public const string ReadPortfolios = "portfolios:read";

    /// <summary>Place and cancel orders.</summary>
    public const string Trade = "orders:trade";

    /// <summary>Manage one's own price alerts. Every role may: alerts are personal and change nothing else.</summary>
    public const string ManageAlerts = "alerts:manage";
}

internal static class AuthSetup
{
    public static IServiceCollection AddAuth(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, SigningKeyRing>((bearer, jwt, keys) =>
            {
                bearer.MapInboundClaims = false;
                // Browsers cannot set headers on a WebSocket, so the price hub, and only the hub,
                // also takes the token from the query string. Neither nginx nor the API logs it.
                bearer.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if (context.Request.Path.StartsWithSegments(PriceHub.Path))
                        {
                            context.Token = context.Request.Query["access_token"];
                        }

                        return Task.CompletedTask;
                    },
                };
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKeys = keys.ValidationKeys,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ClockSkew = jwt.Value.ClockSkew,
                    NameClaimType = AccessTokenIssuer.SubjectClaim,
                    RoleClaimType = AccessTokenIssuer.RoleClaim,
                };
            });

        services.AddAuthorizationBuilder()
            // Deny by default: an endpoint without its own policy still needs a signed-in user.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.ReadPortfolios, policy => policy.RequireRole(Roles.Viewer, Roles.Trader, Roles.Admin))
            .AddPolicy(Policies.Trade, policy => policy.RequireRole(Roles.Trader))
            .AddPolicy(Policies.ManageAlerts, policy => policy.RequireRole(Roles.Viewer, Roles.Trader, Roles.Admin));

        return services;
    }
}
