using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace ConsultaDoc.IntegrationTests.Questions;

/// <summary>Um LLM roteirizado: devolve os pedaços na ordem e guarda o que recebeu.</summary>
public sealed class FakeChatClient : IChatClient
{
    public const string Modelo = "modelo-falso";

    public string[] Pedacos { get; set; } = ["Resposta."];

    /// <summary><c>null</c>: o provedor não informa os tokens.</summary>
    public UsageDetails? Uso { get; set; }

    /// <summary>Por que o LLM parou, no último pedaço.</summary>
    public ChatFinishReason Motivo { get; set; } = ChatFinishReason.Stop;

    /// <summary>O provedor cai depois de enviar os pedaços.</summary>
    public bool CaiNoFim { get; set; }

    public List<IReadOnlyList<ChatMessage>> Pedidos { get; } = [];

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Pedidos.Add([.. messages]);
        foreach (var pedaco in Pedacos)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, pedaco) { ModelId = Modelo };
        }
        if (CaiNoFim)
            throw new HttpRequestException("503 (Service Unavailable)");
        yield return new ChatResponseUpdate { ModelId = Modelo, FinishReason = Motivo };
        if (Uso is not null)
            yield return new ChatResponseUpdate(ChatRole.Assistant, [new UsageContent(Uso)]) { ModelId = Modelo };
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("A resposta sai sempre em streaming.");

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
