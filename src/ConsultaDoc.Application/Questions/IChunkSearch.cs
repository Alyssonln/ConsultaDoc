namespace ConsultaDoc.Application.Questions;

/// <summary>Um trecho encontrado pela busca, com o documento e a página de onde saiu.</summary>
public sealed record FoundChunk(Guid DocumentId, string DocumentTitle, int Page, string Text);

public interface IChunkSearch
{
    /// <summary>
    /// Os trechos mais próximos do vetor (cosseno), do mais próximo ao mais distante, entre os documentos Prontos
    /// vetorizados com o modelo de embedding atual.
    /// </summary>
    Task<IReadOnlyList<FoundChunk>> FindNearestAsync(float[] questionVector, int count, CancellationToken ct);
}
