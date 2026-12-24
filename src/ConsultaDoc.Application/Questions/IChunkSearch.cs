using ConsultaDoc.Domain;

namespace ConsultaDoc.Application.Questions;

/// <summary>Um trecho encontrado pela busca, com o documento e a página de onde saiu.</summary>
public sealed record FoundChunk(Guid Id, Guid DocumentId, string DocumentTitle, int Page, string Text);

public interface IChunkSearch
{
    /// <summary>
    /// Se o escopo tem algum documento pesquisável: Pronto e vetorizado com o modelo de embedding atual.
    /// </summary>
    Task<bool> HasSearchableDocumentsAsync(Scope scope, CancellationToken ct);

    /// <summary>
    /// Busca híbrida nos documentos pesquisáveis do escopo: por significado (o vetor da pergunta) e por palavra-chave
    /// (o texto dela). Devolve os trechos que vão ao LLM, do melhor ao pior.
    /// </summary>
    Task<IReadOnlyList<FoundChunk>> FindAsync(string question, float[] questionVector, Scope scope, CancellationToken ct);
}
