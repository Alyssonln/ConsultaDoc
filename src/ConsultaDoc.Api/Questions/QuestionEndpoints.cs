using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using ConsultaDoc.Application.Questions;
using ConsultaDoc.Domain;

namespace ConsultaDoc.Api.Questions;

/// <summary>Sem <paramref name="Escopo"/>, a pergunta vale para todos os documentos.</summary>
public sealed record QuestionRequest(string? Pergunta, ScopeRequest? Escopo);

/// <summary><paramref name="Tipo"/> é <c>Todos</c>, <c>Colecao</c> ou <c>Documento</c>; os dois últimos pedem o <paramref name="Id"/>.</summary>
public sealed record ScopeRequest(string? Tipo, Guid? Id)
{
    /// <summary><c>null</c> se o pedido é inválido.</summary>
    public Scope? ToScope() => (Tipo, Id) switch
    {
        ("Todos", _) => new Scope.AllDocuments(),
        ("Colecao", { } id) => new Scope.OneCollection(id),
        ("Documento", { } id) => new Scope.OneDocument(id),
        _ => null,
    };
}

/// <summary>Os dados do evento <c>texto</c>.</summary>
public sealed record PartialTextResponse(string Texto);

/// <summary>Os dados do evento <c>erro</c>.</summary>
public sealed record AnswerErrorResponse(string Mensagem);

public sealed record CitationResponse(int Numero, Guid DocumentoId, string TituloDocumento, int Pagina, string TextoTrecho);

/// <summary>Os dados do evento <c>final</c>. O front tem a mesma forma em <c>AnswerItem</c>.</summary>
public sealed record AnswerResponse(
    string Status,
    string Texto,
    IEnumerable<CitationResponse> Citacoes,
    string? Modelo,
    long? TokensEntrada,
    long? TokensSaida,
    long LatenciaMs,
    string? TraceId)
{
    public static AnswerResponse From(Answer answer) => new(
        answer.Status.ToString(),
        answer.Text,
        answer.Citations.Select(c => new CitationResponse(c.Number, c.DocumentId, c.DocumentTitle, c.Page, c.ChunkText)),
        answer.Model,
        answer.InputTokens,
        answer.OutputTokens,
        (long)answer.Latency.TotalMilliseconds,
        answer.TraceId);
}

public static class QuestionEndpoints
{
    /// <summary>Responde por SSE: eventos <c>texto</c> e, no fim, um evento <c>final</c> ou <c>erro</c>.</summary>
    public static void MapQuestions(this IEndpointRouteBuilder app) =>
        app.MapPost("/ask", (QuestionRequest request, QuestionAnswerer answerer, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Pergunta))
                return Results.Problem("Escreva uma pergunta.", statusCode: StatusCodes.Status400BadRequest);
            if ((request.Escopo is null ? new Scope.AllDocuments() : request.Escopo.ToScope()) is not { } scope)
                return Results.Problem("Escopo inválido.", statusCode: StatusCodes.Status400BadRequest);

            return TypedResults.ServerSentEvents(StreamAsync(answerer.AskAsync(request.Pergunta.Trim(), scope, ct), ct));
        });

    private static async IAsyncEnumerable<SseItem<object>> StreamAsync(
        IAsyncEnumerable<AnswerEvent> events, [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var answerEvent in events.WithCancellation(ct))
            yield return answerEvent switch
            {
                AnswerEvent.Partial(var text) => new SseItem<object>(new PartialTextResponse(text), "texto"),
                AnswerEvent.Completed(var answer) => new SseItem<object>(AnswerResponse.From(answer), "final"),
                AnswerEvent.Failed => new SseItem<object>(
                    new AnswerErrorResponse("Não foi possível concluir a resposta. Tente novamente."), "erro"),
                var other => throw new InvalidOperationException($"Evento de resposta desconhecido: {other}."),
            };
    }
}
