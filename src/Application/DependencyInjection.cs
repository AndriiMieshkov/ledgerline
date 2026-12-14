using Microsoft.Extensions.DependencyInjection;

namespace Ledgerline.Application;

public static class DependencyInjection
{
    /// <summary>Registers use-case handlers and their pipeline. Called once from the Api composition root.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services;
    }
}
