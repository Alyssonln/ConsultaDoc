using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace ConsultaDoc.Infrastructure.Health;

/// <summary>Confirma que o banco responde. Também acorda o Neon junto com a API.</summary>
internal sealed class PostgresHealthCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = dataSource.CreateCommand("SELECT 1");
            await command.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException)
        {
            return HealthCheckResult.Unhealthy("O banco não respondeu.", ex);
        }
    }
}
