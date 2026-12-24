using ConsultaDoc.Application.Documents;
using ConsultaDoc.Domain;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ConsultaDoc.Application.Ingestion;

/// <summary>Leva um documento de Processando a Pronto (extração, trechos e vetores) ou a Erro, com o motivo.</summary>
public sealed partial class DocumentIngestor(
    IDocumentRepository documents,
    IPdfStorage storage,
    IPdfReader reader,
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    IOptions<ChunkingOptions> chunking,
    IOptions<EmbeddingOptions> embedding,
    ILogger<DocumentIngestor> logger)
{
    private const int EmbeddingBatchSize = 20;

    public async Task IngestAsync(Guid documentId, CancellationToken ct)
    {
        var document = await documents.FindAsync(documentId, ct);
        if (document is not { Status: DocumentStatus.Processando })
            return;

        var failure = "Não foi possível abrir o PDF guardado.";
        try
        {
            await using var pdf = await storage.OpenAsync(document.StorageKey, ct);

            failure = "Não foi possível ler o PDF (arquivo corrompido).";
            var drafts = SplitPages(pdf, ct);
            if (drafts.Count == 0)
            {
                document.MarkFailed("O PDF não tem texto suficiente (parece escaneado).");
                await documents.SaveAsync(document, [], ct);
                return;
            }

            failure = "Não foi possível gerar os vetores do documento.";
            var chunks = await EmbedAsync(document, drafts, ct);

            failure = "Não foi possível gravar os trechos do documento.";
            document.MarkReady(embedding.Value.Modelo, embedding.Value.Dimensoes);
            await documents.SaveAsync(document, chunks, ct);
            LogReady(documentId, chunks.Count);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            LogFailed(ex, documentId, failure);
            document.MarkFailed(failure);
            await documents.SaveAsync(document, [], ct);
        }
    }

    private List<ChunkDraft> SplitPages(Stream pdf, CancellationToken ct)
    {
        var drafts = new List<ChunkDraft>();
        foreach (var page in reader.ReadPages(pdf))
        {
            ct.ThrowIfCancellationRequested();
            drafts.AddRange(ChunkSplitter.Split(page, chunking.Value));
        }
        return drafts;
    }

    private async Task<List<Chunk>> EmbedAsync(Document document, List<ChunkDraft> drafts, CancellationToken ct)
    {
        var chunks = new List<Chunk>(drafts.Count);
        foreach (var batch in drafts.Chunk(EmbeddingBatchSize))
        {
            var vectors = await embeddings.GenerateAsync(
                batch.Select(draft => EmbeddingInput(document.Title, draft.Text)), cancellationToken: ct);
            if (vectors.Count != batch.Length)
                throw new InvalidOperationException($"O provedor devolveu {vectors.Count} vetores para {batch.Length} trechos.");

            chunks.AddRange(batch.Zip(vectors, (draft, vector) =>
                new Chunk(document.Id, draft.Page, draft.Order, draft.Text, vector.Vector.ToArray())));
        }
        return chunks;
    }

    // O gemini-embedding-2 não tem o parâmetro task_type: a tarefa "documento" vai no próprio texto, neste formato.
    private static string EmbeddingInput(string title, string text) => $"title: {title} | text: {text}";

    [LoggerMessage(LogLevel.Information, "Documento {DocumentId} pronto, com {ChunkCount} trechos.")]
    private partial void LogReady(Guid documentId, int chunkCount);

    [LoggerMessage(LogLevel.Error, "A ingestão do documento {DocumentId} falhou: {Reason}")]
    private partial void LogFailed(Exception exception, Guid documentId, string reason);
}
