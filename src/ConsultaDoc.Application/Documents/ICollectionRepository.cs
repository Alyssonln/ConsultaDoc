using ConsultaDoc.Domain;

namespace ConsultaDoc.Application.Documents;

public interface ICollectionRepository
{
    /// <summary>Em ordem alfabética.</summary>
    Task<IReadOnlyList<Collection>> ListAsync(CancellationToken ct);

    Task AddAsync(Collection collection, CancellationToken ct);

    /// <summary>Devolve <c>false</c> se a coleção não existe.</summary>
    Task<bool> RenameAsync(Guid id, string name, CancellationToken ct);

    /// <summary>Os documentos dela ficam sem coleção. Não faz nada se a coleção já não existe.</summary>
    Task RemoveAsync(Guid id, CancellationToken ct);
}
