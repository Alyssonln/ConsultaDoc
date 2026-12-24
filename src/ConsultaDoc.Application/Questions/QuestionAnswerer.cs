using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using ConsultaDoc.Application.Ingestion;
using ConsultaDoc.Domain;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace ConsultaDoc.Application.Questions;

/// <summary>Responde uma pergunta só com os trechos mais próximos dela, citando os que o LLM usou.</summary>
public sealed partial class QuestionAnswerer(
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    IChunkSearch search,
    IChatClient chat,
    TimeProvider time,
    ILogger<QuestionAnswerer> logger)
{
    private const int ChunksPerQuestion = 8;
    private const string NoDocuments = "Não há documentos prontos neste escopo.";

    /// <summary>O último evento é sempre <see cref="AnswerEvent.Completed"/> ou <see cref="AnswerEvent.Failed"/>.</summary>
    public async IAsyncEnumerable<AnswerEvent> AskAsync(string question, Scope scope, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var events = AnswerAsync(question, scope, ct).GetAsyncEnumerator(ct);
        while (true)
        {
            AnswerEvent next;
            try
            {
                if (!await events.MoveNextAsync())
                    yield break;
                next = events.Current;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                LogFailed(ex);
                next = new AnswerEvent.Failed();
            }

            yield return next;
            if (next is AnswerEvent.Failed)
                yield break;
        }
    }

    private async IAsyncEnumerable<AnswerEvent> AnswerAsync(string question, Scope scope, [EnumeratorCancellation] CancellationToken ct)
    {
        var start = time.GetTimestamp();
        if (!await search.HasSearchableDocumentsAsync(scope, ct))
        {
            yield return NoDocumentsSince(start);
            yield break;
        }

        var vector = await embeddings.GenerateVectorAsync(EmbeddingInput.ForQuery(question), cancellationToken: ct);
        var chunks = await search.FindNearestAsync(vector.ToArray(), scope, ChunksPerQuestion, ct);
        if (chunks.Count == 0)
        {
            // O escopo mudou depois da conferência. Sem trechos, o LLM responderia por conta própria.
            yield return NoDocumentsSince(start);
            yield break;
        }

        var text = new StringBuilder();
        string? model = null;
        UsageDetails? usage = null;
        ChatFinishReason? finishReason = null;
        await foreach (var update in chat.GetStreamingResponseAsync(AnswerPrompt.Build(question, chunks), cancellationToken: ct))
        {
            model = update.ModelId ?? model;
            finishReason = update.FinishReason ?? finishReason;
            usage = update.Contents.OfType<UsageContent>().LastOrDefault()?.Details ?? usage;
            if (update.Text.Length == 0)
                continue;
            text.Append(update.Text);
            yield return new AnswerEvent.Partial(update.Text);
        }

        // Uma resposta cortada (limite de tokens, filtro de conteúdo) ou vazia não pode passar por completa.
        if (finishReason == ChatFinishReason.Length || finishReason == ChatFinishReason.ContentFilter || string.IsNullOrWhiteSpace(text.ToString()))
            throw new InvalidOperationException($"O LLM não terminou a resposta (motivo: {finishReason?.Value ?? "não informado"}).");

        var resolved = CitationMarkers.Resolve(text.ToString(), chunks.Count);
        yield return new AnswerEvent.Completed(new Answer(
            AnswerStatus.Respondida,
            resolved.Text,
            [.. resolved.CitedSources.Select((source, i) => Cite(i + 1, chunks[source - 1]))],
            model,
            usage?.InputTokenCount,
            usage?.OutputTokenCount,
            time.GetElapsedTime(start),
            Activity.Current?.TraceId.ToString()));
    }

    private AnswerEvent.Completed NoDocumentsSince(long start) => new(new Answer(
        AnswerStatus.SemDocumentos,
        NoDocuments,
        Citations: [],
        Model: null,
        InputTokens: null,
        OutputTokens: null,
        time.GetElapsedTime(start),
        Activity.Current?.TraceId.ToString()));

    private static Citation Cite(int number, FoundChunk chunk) =>
        new(number, chunk.DocumentId, chunk.DocumentTitle, chunk.Page, chunk.Text);

    [LoggerMessage(LogLevel.Error, "A resposta a uma pergunta falhou.")]
    private partial void LogFailed(Exception exception);
}
