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

    /// <summary>Grava o documento e os trechos novos numa transação.</summary>
    Task SaveAsync(Document document, IReadOnlyList<Chunk> newChunks, CancellationToken ct);
}
