using System.Threading.Channels;

namespace ConsultaDoc.Application.Ingestion;

/// <summary>Fila em memória só com os ids; os dados do documento ficam no banco.</summary>
public sealed class IngestionQueue
{
    private readonly Channel<Guid> _ids = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });

    public void Enqueue(Guid documentId) => _ids.Writer.TryWrite(documentId);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct) => _ids.Reader.ReadAllAsync(ct);
}
