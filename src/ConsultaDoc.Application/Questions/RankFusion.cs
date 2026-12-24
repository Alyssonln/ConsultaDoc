namespace ConsultaDoc.Application.Questions;

/// <summary>
/// Junta os dois lados da busca híbrida por Reciprocal Rank Fusion: cada lado soma 1 / (k + posição). Só a posição
/// conta, porque o cosseno e a nota do full-text não são comparáveis.
/// </summary>
public static class RankFusion
{
    /// <summary>
    /// Os trechos que vão ao LLM, do melhor ao pior. No empate, a ordem é a da busca por significado, que vem antes da
    /// busca por palavra-chave. O limite por documento não se aplica se um só documento tiver candidatos.
    /// </summary>
    public static IReadOnlyList<FoundChunk> Fuse(
        IReadOnlyList<FoundChunk> byMeaning, IReadOnlyList<FoundChunk> byKeyword, SearchOptions options)
    {
        var ranked = Score(byMeaning).Concat(Score(byKeyword))
            .GroupBy(item => item.Chunk.Id, (_, items) => items.ToList())
            .OrderByDescending(items => items.Sum(item => item.Score)) // estável: o empate mantém a ordem de chegada
            .Select(items => items[0].Chunk)
            .ToList();

        var oneDocument = ranked.DistinctBy(chunk => chunk.DocumentId).Count() == 1;
        var limit = oneDocument ? int.MaxValue : options.MaximoPorDocumento;
        var taken = new Dictionary<Guid, int>();
        return [.. ranked.Where(TakeDocumentSlot).Take(options.TrechosPorPergunta)];

        IEnumerable<(FoundChunk Chunk, double Score)> Score(IReadOnlyList<FoundChunk> side) =>
            side.Select((chunk, index) => (chunk, 1.0 / (options.KDoRrf + index + 1)));

        bool TakeDocumentSlot(FoundChunk chunk)
        {
            var count = taken.GetValueOrDefault(chunk.DocumentId) + 1;
            taken[chunk.DocumentId] = count;
            return count <= limit;
        }
    }
}
