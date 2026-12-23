using ConsultaDoc.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ConsultaDoc.IntegrationTests;

public sealed class ApiFactory(
    string connectionString,
    string environment = "Development",
    IReadOnlyDictionary<string, string>? settings = null)
    : WebApplicationFactory<Program>
{
    /// <summary>Porta 1: nada escuta nela, então a conexão é recusada na hora, sem precisar de Docker.</summary>
    public const string BancoInacessivel = "Host=127.0.0.1;Port=1;Username=x;Password=x;Database=x;Timeout=2";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting($"ConnectionStrings:{DependencyInjection.ConnectionStringName}", connectionString);
        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
            builder.UseSetting(key, value);
    }
}
