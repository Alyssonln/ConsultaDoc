namespace ConsultaDoc.Domain;

public enum AnswerStatus
{
    /// <summary>Resposta completa ou parcial, com ou sem citação.</summary>
    Respondida,
}

/// <summary>A referência da resposta a um trecho. <paramref name="Number"/> é o [n] do texto definitivo.</summary>
public sealed record Citation(int Number, Guid DocumentId, string DocumentTitle, int Page, string ChunkText);

/// <summary>A resposta terminada, com os marcadores já validados e renumerados. O provedor pode não informar os tokens.</summary>
public sealed record Answer(
    AnswerStatus Status,
    string Text,
    IReadOnlyList<Citation> Citations,
    string? Model,
    long? InputTokens,
    long? OutputTokens,
    TimeSpan Latency,
    string? TraceId);
