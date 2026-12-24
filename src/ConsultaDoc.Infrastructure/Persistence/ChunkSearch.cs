using System.Globalization;
using ConsultaDoc.Application.Ingestion;
using ConsultaDoc.Application.Questions;
using ConsultaDoc.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace ConsultaDoc.Infrastructure.Persistence;

internal sealed class ChunkSearch(ConsultaDocDbContext db, IOptions<EmbeddingOptions> embedding, IOptions<SearchOptions> search)
    : IChunkSearch
{
    public Task<bool> HasSearchableDocumentsAsync(Scope scope, CancellationToken ct) => SearchableDocuments(scope).AnyAsync(ct);

    public async Task<IReadOnlyList<FoundChunk>> FindAsync(
        string question, float[] questionVector, Scope scope, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await SetIndexParametersAsync(ct);
        var byMeaning = await FindByMeaningAsync(questionVector, scope, ct);
        var byKeyword = await FindByKeywordAsync(question, scope, ct);
        return RankFusion.Fuse(byMeaning, byKeyword, search.Value);
    }

    // Sem a busca iterativa, o índice HNSW para nos primeiros candidatos e só depois aplica o filtro: um escopo pequeno
    // poderia ficar sem nenhum trecho. O "true" faz o papel do SET LOCAL, que não aceita parâmetros: vale só nesta transação.
    private Task SetIndexParametersAsync(CancellationToken ct)
    {
        var efSearch = search.Value.HnswEfSearch.ToString(CultureInfo.InvariantCulture);
        var maxScanTuples = search.Value.HnswMaxScanTuples.ToString(CultureInfo.InvariantCulture);
        return db.Database.ExecuteSqlAsync($"""
            SELECT set_config('hnsw.iterative_scan', 'strict_order', true),
                   set_config('hnsw.ef_search', {efSearch}, true),
                   set_config('hnsw.max_scan_tuples', {maxScanTuples}, true)
            """, ct);
    }

    private Task<List<FoundChunk>> FindByMeaningAsync(float[] questionVector, Scope scope, CancellationToken ct)
    {
        var vector = new Vector(questionVector); // o conversor da coluna não vale para o parâmetro
        return (
            from chunk in db.Chunks
            join document in SearchableDocuments(scope) on chunk.DocumentId equals document.Id
            orderby chunk.Embedding.CosineDistance(vector)
            select new FoundChunk(chunk.Id, document.Id, document.Title, chunk.Page, chunk.Text))
            .Take(search.Value.Candidatos)
            .ToListAsync(ct);
    }

    private async Task<List<FoundChunk>> FindByKeywordAsync(string question, Scope scope, CancellationToken ct)
    {
        var terms = TermNormalizer.NormalizeQuestion(question);

        // O ts_rank_cd não dá mais peso a termos raros: numa pergunta como "o que a NR-12 exige?", os trechos que só
        // repetem "exige" passariam na frente. Se o escopo tem o código, só entram os trechos com ele.
        var codes = TermNormalizer.FindCodes(terms);
        if (codes.Count > 0 && await MatchAsync(string.Join(' ', codes), terms, scope, ct) is { Count: > 0 } withCode)
            return withCode;
        return await MatchAsync(terms, terms, scope, ct);
    }

    /// <summary>Os trechos com algum termo de <paramref name="required"/>, ordenados pelos termos de <paramref name="ranking"/>.</summary>
    private Task<List<FoundChunk>> MatchAsync(string required, string ranking, Scope scope, CancellationToken ct)
    {
        // websearch_to_tsquery aceita qualquer texto sem erro de sintaxe, mas exige todos os termos, o que uma pergunta
        // inteira quase nunca cumpre: aqui basta um (OU), mesmo nas partes de um termo composto (<->). Sem tirar o "!",
        // um "-termo" casaria com quase todos os trechos.
        var matches = db.Database.SqlQuery<KeywordMatch>($"""
            SELECT c."Id", ts_rank_cd(c."SearchVector", q.ranking) AS "Rank"
            FROM "Chunks" c
            CROSS JOIN (
                SELECT
                    regexp_replace(replace(websearch_to_tsquery('pt_unaccent', {required})::text,
                        '!', ''), ' (&|<->|<[0-9]+>) ', ' | ', 'g')::tsquery AS required,
                    regexp_replace(replace(websearch_to_tsquery('pt_unaccent', {ranking})::text,
                        '!', ''), ' (&|<->|<[0-9]+>) ', ' | ', 'g')::tsquery AS ranking) q
            WHERE c."SearchVector" @@ q.required
            """);
        return (
            from match in matches
            join chunk in db.Chunks on match.Id equals chunk.Id
            join document in SearchableDocuments(scope) on chunk.DocumentId equals document.Id
            orderby match.Rank descending, chunk.Id
            select new FoundChunk(chunk.Id, document.Id, document.Title, chunk.Page, chunk.Text))
            .Take(search.Value.Candidatos)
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

    private sealed record KeywordMatch(Guid Id, float Rank);
}
