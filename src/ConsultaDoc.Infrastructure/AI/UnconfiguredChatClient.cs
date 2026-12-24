using Microsoft.Extensions.AI;

namespace ConsultaDoc.Infrastructure.AI;

/// <summary>Sem a chave do provedor, a API sobe normalmente e só as perguntas falham, com este motivo no log.</summary>
internal sealed class UnconfiguredChatClient : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) => throw Missing();

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) => throw Missing();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }

    private static InvalidOperationException Missing() => new($"A chave '{ChatProviderOptions.Section}:Chave' não foi configurada.");
}
