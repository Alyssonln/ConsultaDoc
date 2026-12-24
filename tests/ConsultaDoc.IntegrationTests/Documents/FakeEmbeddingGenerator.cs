using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.AI;

namespace ConsultaDoc.IntegrationTests.Documents;

/// <summary>Embeddings falsos determinísticos: o mesmo texto dá sempre o mesmo vetor, de norma 1.</summary>
public sealed class FakeEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    /// <summary>Um texto com esta marca faz o provedor falhar.</summary>
    public const string Falha = "PROVEDOR-FORA-DO-AR";

    private readonly TaskCompletionSource _liberado = new();
    private readonly TaskCompletionSource _pedido = new();
    private volatile bool _pausado;

    private readonly ConcurrentDictionary<string, float[]> _fixos = new();

    public ConcurrentQueue<string> Entradas { get; } = new();

    /// <summary>Segura os embeddings até <see cref="Liberar"/>, para observar o documento em Processando.</summary>
    public void Pausar() => _pausado = true;

    /// <summary>Espera o primeiro pedido de embeddings chegar.</summary>
    public Task EsperarPedido(CancellationToken ct) => _pedido.Task.WaitAsync(ct);

    public void Liberar() => _liberado.TrySetResult();

    /// <summary>Dá um vetor escolhido a um texto, para controlar a que ele fica próximo.</summary>
    public void Fixar(string texto, float[] vetor) => _fixos[texto] = vetor;

    public static float[] Vetor(string texto)
    {
        var random = new Random(BitConverter.ToInt32(SHA256.HashData(Encoding.UTF8.GetBytes(texto))));
        var vetor = Enumerable.Range(0, 768).Select(_ => random.NextSingle() - 0.5f).ToArray();
        var norma = MathF.Sqrt(vetor.Sum(v => v * v));
        return [.. vetor.Select(v => v / norma)];
    }

    public async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        _pedido.TrySetResult();
        if (_pausado)
            await _liberado.Task.WaitAsync(cancellationToken);

        var textos = values.ToList();
        if (textos.Any(t => t.Contains(Falha)))
            throw new HttpRequestException("503 (Service Unavailable)");
        textos.ForEach(Entradas.Enqueue);
        return [.. textos.Select(t => new Embedding<float>(_fixos.GetValueOrDefault(t) ?? Vetor(t)))];
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
