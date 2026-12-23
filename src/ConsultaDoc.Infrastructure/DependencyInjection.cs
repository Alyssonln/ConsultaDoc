using ConsultaDoc.Infrastructure.Health;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ConsultaDoc.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "consultadoc";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"A connection string '{ConnectionStringName}' não foi configurada.");

        services.AddNpgsqlDataSource(connectionString);
        services.AddHealthChecks().AddCheck<PostgresHealthCheck>("postgres");

        return services;
    }
}
