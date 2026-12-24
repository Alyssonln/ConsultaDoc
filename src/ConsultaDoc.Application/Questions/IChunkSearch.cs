using ConsultaDoc.Domain;

namespace ConsultaDoc.Application.Questions;

/// <summary>Um trecho encontrado pela busca, com o documento e a página de onde saiu.</summary>
public sealed record FoundChunk(Guid DocumentId, string DocumentTitle, int Page, string Text);

public interface IChunkSearch
{
    /// <summary>
    /// Se o escopo tem algum documento pesquisável: Pronto e vetorizado com o modelo de embedding atual.
    /// </summary>
    Task<bool> HasSearchableDocumentsAsync(Scope scope, CancellationToken ct);

    /// <summary>
    /// Os trechos mais próximos do vetor (cosseno), do mais próximo ao mais distante, entre os documentos
    /// pesquisáveis do escopo.
    /// </summary>
    Task<IReadOnlyList<FoundChunk>> FindNearestAsync(float[] questionVector, Scope scope, int count, CancellationToken ct);
}
