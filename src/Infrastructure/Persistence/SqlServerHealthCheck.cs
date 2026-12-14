using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Ledgerline.Infrastructure.Persistence;

/// <summary>Readiness check: the API is ready only when SQL Server accepts a query.</summary>
internal sealed class SqlServerHealthCheck(IOptions<DatabaseOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = new SqlConnection(options.Value.ConnectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1";
            await command.ExecuteScalarAsync(cancellationToken);

            return HealthCheckResult.Healthy();
        }
        catch (SqlException ex)
        {
            // The exception goes to the health-check log, not to the response body.
            return HealthCheckResult.Unhealthy("Database is unreachable.", ex);
        }
    }
}
