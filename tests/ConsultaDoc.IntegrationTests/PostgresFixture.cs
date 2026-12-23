using Testcontainers.PostgreSql;

namespace ConsultaDoc.IntegrationTests;

/// <summary>Postgres real, na mesma imagem do Neon (pgvector 0.8.7 sobre PG 18).</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    // Mesma imagem do AppHost (src/ConsultaDoc.AppHost/AppHost.cs): mantenha as duas em sincronia.
    public const string Image = "pgvector/pgvector:0.8.7-pg18";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(Image).Build();

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}
