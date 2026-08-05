using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace ValueCheck.Api.Services;

public sealed class SqlConnectivityHealthCheck : IHealthCheck
{
    private readonly SqlOptions _options;
    private readonly ILogger<SqlConnectivityHealthCheck> _logger;

    public SqlConnectivityHealthCheck(IOptions<SqlOptions> options, ILogger<SqlConnectivityHealthCheck> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!_options.IsConfigured)
        {
            return HealthCheckResult.Degraded("Azure SQL is not configured.");
        }

        try
        {
            await using var connection = new SqlConnection(_options.BuildConnectionString());
            await connection.OpenAsync(cancellationToken);

            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1";
            command.CommandTimeout = Math.Max(1, _options.ConnectionTimeoutSeconds);

            var result = await command.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt32(result) == 1
                ? HealthCheckResult.Healthy("Azure SQL connectivity succeeded.")
                : HealthCheckResult.Unhealthy("Azure SQL connectivity returned an unexpected probe response.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Azure SQL connectivity probe failed.");
            return HealthCheckResult.Unhealthy("Azure SQL connectivity failed. Check VNet/private endpoint routing, DNS, and Entra SQL permissions.", ex);
        }
    }
}