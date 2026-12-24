using ConsultaDoc.Application.Ingestion;
using ConsultaDoc.Application.Questions;
using ConsultaDoc.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace ConsultaDoc.Infrastructure.Persistence;

internal sealed class ChunkSearch(ConsultaDocDbContext db, IOptions<EmbeddingOptions> embedding) : IChunkSearch
{
    public Task<bool> HasSearchableDocumentsAsync(Scope scope, CancellationToken ct) => SearchableDocuments(scope).AnyAsync(ct);

    public async Task<IReadOnlyList<FoundChunk>> FindNearestAsync(
        float[] questionVector, Scope scope, int count, CancellationToken ct)
    {
        var vector = new Vector(questionVector); // o conversor da coluna não vale para o parâmetro

        // Sem isto, o índice HNSW para nos primeiros candidatos e só depois aplica o filtro: um escopo pequeno
        // poderia ficar sem nenhum trecho.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SET LOCAL hnsw.iterative_scan = strict_order", ct);
        return await (
            from chunk in db.Chunks
            join document in SearchableDocuments(scope) on chunk.DocumentId equals document.Id
            orderby chunk.Embedding.CosineDistance(vector)
            select new FoundChunk(document.Id, document.Title, chunk.Page, chunk.Text))
            .Take(count)
            .ToListAsync(ct);
    }

    private IQueryable<Document> SearchableDocuments(Scope scope)
    {
        var (model, dimensions) = (embedding.Value.Modelo, embedding.Value.Dimensoes);
        var searchable = db.Documents.Where(d =>
            d.Status == DocumentStatus.Pronto && d.EmbeddingModel == model && d.EmbeddingDimensions == dimensions);
        return scope switch
        {
            Scope.AllDocuments => searchable,
            Scope.OneCollection(var id) => searchable.Where(d => d.CollectionId == id),
            Scope.OneDocument(var id) => searchable.Where(d => d.Id == id),
            _ => throw new InvalidOperationException($"Escopo desconhecido: {scope}."),
        };
    }
}
