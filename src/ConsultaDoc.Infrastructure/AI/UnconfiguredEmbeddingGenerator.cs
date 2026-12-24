using ConsultaDoc.Application.Ingestion;
using Microsoft.Extensions.AI;

namespace ConsultaDoc.Infrastructure.AI;

/// <summary>Sem a chave do provedor, a API sobe normalmente e só a ingestão falha, com este motivo no log.</summary>
internal sealed class UnconfiguredEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException($"A chave '{EmbeddingOptions.Section}:Chave' não foi configurada.");

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
