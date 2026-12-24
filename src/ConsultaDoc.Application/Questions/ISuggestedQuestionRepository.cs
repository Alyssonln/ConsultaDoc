using ConsultaDoc.Domain;

namespace ConsultaDoc.Application.Questions;

public interface ISuggestedQuestionRepository
{
    /// <summary>Na ordem em que foram criadas.</summary>
    Task<IReadOnlyList<SuggestedQuestion>> ListAsync(CancellationToken ct);

    Task AddAsync(SuggestedQuestion question, CancellationToken ct);

    /// <summary>Não faz nada se a pergunta já não existe.</summary>
    Task RemoveAsync(Guid id, CancellationToken ct);
}
