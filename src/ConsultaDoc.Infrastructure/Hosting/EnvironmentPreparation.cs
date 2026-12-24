using ConsultaDoc.Infrastructure.Persistence;
using ConsultaDoc.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ConsultaDoc.Infrastructure.Hosting;

/// <summary>
/// Aplica as migrações e cria o bucket antes de a API aceitar requisições. Só no ambiente local e nos testes:
/// em produção, o deploy aplica as migrações e o bucket já existe.
/// </summary>
internal sealed class EnvironmentPreparation(IServiceScopeFactory scopes, S3PdfStorage storage) : IHostedService
{
    public const string EnabledKey = "Ambiente:PrepararNaInicializacao";

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ConsultaDocDbContext>().Database.MigrateAsync(cancellationToken);
        await storage.EnsureBucketAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
