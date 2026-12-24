using ConsultaDoc.Domain;

namespace ConsultaDoc.Application.Documents;

public interface IDocumentRepository
{
    /// <summary>Os mais recentes primeiro.</summary>
    Task<IReadOnlyList<Document>> ListAsync(CancellationToken ct);

    Task<Document?> FindAsync(Guid id, CancellationToken ct);

    Task<Document?> FindByHashAsync(string sha256, CancellationToken ct);

    /// <summary>Devolve <c>false</c>, sem gravar, se outro documento já tem o mesmo SHA-256.</summary>
    Task<bool> TryAddAsync(Document document, CancellationToken ct);

    /// <summary>Muda a coleção do documento (<c>null</c>: nenhuma). Devolve <c>false</c> se o documento ou a coleção não existe.</summary>
    Task<bool> MoveToCollectionAsync(Guid id, Guid? collectionId, CancellationToken ct);

    /// <summary>
    /// Grava o documento e os trechos novos numa transação. A coleção fica como está no banco:
    /// só <see cref="MoveToCollectionAsync"/> a muda, e isso pode ter acontecido depois que <paramref name="document"/> foi lido.
    /// </summary>
    Task SaveAsync(Document document, IReadOnlyList<Chunk> newChunks, CancellationToken ct);
}
