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
    public async Task<IReadOnlyList<FoundChunk>> FindNearestAsync(float[] questionVector, int count, CancellationToken ct)
    {
        var vector = new Vector(questionVector); // o conversor da coluna não vale para o parâmetro
        var (model, dimensions) = (embedding.Value.Modelo, embedding.Value.Dimensoes);
        return await (
            from chunk in db.Chunks
            join document in db.Documents on chunk.DocumentId equals document.Id
            where document.Status == DocumentStatus.Pronto
                && document.EmbeddingModel == model && document.EmbeddingDimensions == dimensions
            orderby chunk.Embedding.CosineDistance(vector)
            select new FoundChunk(document.Id, document.Title, chunk.Page, chunk.Text))
            .Take(count)
            .ToListAsync(ct);
    }
}
