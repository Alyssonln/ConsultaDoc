using ConsultaDoc.Application.Ingestion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ConsultaDoc.Infrastructure.Hosting;

/// <summary>Processa um documento por vez, na ordem de envio: a cota de embeddings é compartilhada.</summary>
internal sealed partial class IngestionWorker(
    IngestionQueue queue, IServiceScopeFactory scopes, ILogger<IngestionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var documentId in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<DocumentIngestor>().IngestAsync(documentId, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Nem o Erro pôde ser gravado (o banco caiu, por exemplo). A fila continua.
                LogAbandoned(ex, documentId);
            }
        }
    }

    [LoggerMessage(LogLevel.Error, "O documento {DocumentId} saiu da fila sem terminar.")]
    private partial void LogAbandoned(Exception exception, Guid documentId);
}
