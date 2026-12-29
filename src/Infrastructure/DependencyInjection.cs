using Ledgerline.Application.Abstractions.Identity;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Domain.Instruments;
using Ledgerline.Infrastructure.Identity;
using Ledgerline.Infrastructure.Market;
using Ledgerline.Infrastructure.Persistence;
using Ledgerline.Infrastructure.Persistence.Idempotency;
using Ledgerline.Infrastructure.Persistence.Queries;
using Ledgerline.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Identity;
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

        services.AddIdentityCore<ApplicationUser>(identity =>
            {
                // Length over composition (NIST SP 800-63B), with a little composition as a floor.
                identity.Password.RequiredLength = 12;
                identity.Password.RequiredUniqueChars = 4;
                identity.Password.RequireDigit = true;
                identity.Password.RequireLowercase = true;
                identity.Password.RequireUppercase = true;
                identity.Password.RequireNonAlphanumeric = false;

                identity.Lockout.AllowedForNewUsers = true;
                identity.Lockout.MaxFailedAccessAttempts = 5;
                identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                identity.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<LedgerlineDbContext>();
        services.AddScoped<IAuthService, AuthService>();
        services.Configure<DemoDataOptions>(configuration.GetSection(DemoDataOptions.SectionName));

        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddDbContext<LedgerlineDbContext>((provider, options) =>
            options.UseSqlServer(provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IPortfolioRepository, PortfolioRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IInstrumentRepository, InstrumentRepository>();
        services.AddScoped<IPriceAlertRepository, PriceAlertRepository>();
        services.AddScoped<IValueSnapshotRepository, ValueSnapshotRepository>();
        services.AddScoped<IPriceAlertQueries, PriceAlertQueries>();
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IIdempotencyStore, IdempotencyStore>();
        services.AddScoped<IPortfolioQueries, PortfolioQueries>();
        services.AddScoped<IOrderQueries, OrderQueries>();
        services.AddScoped<IInstrumentQueries, InstrumentQueries>();

        services.AddOptions<PriceSimulatorOptions>()
            .Bind(configuration.GetSection(PriceSimulatorOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton(provider =>
        {
            var simulator = provider.GetRequiredService<IOptions<PriceSimulatorOptions>>().Value;
            return new PriceWalk(simulator.MaxMovePercent / 100m, simulator.Seed is { } seed ? new Random(seed) : new Random());
        });
        services.AddHostedService<PriceSimulator>();

        services.AddOptions<ValueRecorderOptions>()
            .Bind(configuration.GetSection(ValueRecorderOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHostedService<ValueRecorder>();

        services.AddHealthChecks()
            .AddCheck<SqlServerHealthCheck>("sqlserver", tags: [HealthCheckTags.Ready]);

        return services;
    }
}
