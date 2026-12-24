using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace ConsultaDoc.Web.Questions;

/// <summary>Um evento da resposta: ou um pedaço de texto, ou a resposta terminada.</summary>
public abstract record AnswerUpdate
{
    public sealed record Partial(string Texto) : AnswerUpdate;

    public sealed record Final(AnswerItem Answer) : AnswerUpdate;
}

/// <summary>A API avisou que a resposta não terminou, ou a conexão caiu antes do evento final.</summary>
public sealed class AnswerInterruptedException() : Exception("A resposta foi interrompida.");

public sealed class QuestionsApi(HttpClient http)
{
    /// <summary>Termina com <see cref="AnswerUpdate.Final"/> ou lança uma exceção.</summary>
    public async IAsyncEnumerable<AnswerUpdate> AskAsync(string question, ScopeItem scope, [EnumeratorCancellation] CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "ask") { Content = JsonContent.Create(new { pergunta = question, escopo = scope }) };
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        await foreach (var item in SseParser.Create(stream).EnumerateAsync(ct))
        {
            switch (item.EventType)
            {
                case "texto":
                    yield return Read<AnswerUpdate.Partial>(item.Data);
                    break;
                case "final":
                    yield return new AnswerUpdate.Final(Read<AnswerItem>(item.Data));
                    yield break;
                case "erro":
                    throw new AnswerInterruptedException();
            }
        }
        throw new AnswerInterruptedException();
    }

    private static T Read<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web) ?? throw new JsonException("Evento vazio.");
}
