using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Infrastructure.Identity;
using Ledgerline.Infrastructure.Persistence;
using Ledgerline.Infrastructure.Persistence.Idempotency;
using Ledgerline.Infrastructure.Persistence.Queries;
using Ledgerline.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ledgerline.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers persistence and external adapters. Called once from the Api composition root.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
        services.AddSingleton<SigningKeyRing>();
        services.AddSingleton<AccessTokenIssuer>();

        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddDbContext<LedgerlineDbContext>((provider, options) =>
            options.UseSqlServer(provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IPortfolioRepository, PortfolioRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IInstrumentRepository, InstrumentRepository>();
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IIdempotencyStore, IdempotencyStore>();
        services.AddScoped<IPortfolioQueries, PortfolioQueries>();
        services.AddScoped<IOrderQueries, OrderQueries>();

        services.AddHealthChecks()
            .AddCheck<SqlServerHealthCheck>("sqlserver", tags: [HealthCheckTags.Ready]);

        return services;
    }
}
