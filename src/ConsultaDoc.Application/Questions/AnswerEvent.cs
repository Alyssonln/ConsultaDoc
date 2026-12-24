using ConsultaDoc.Domain;

namespace ConsultaDoc.Application.Questions;

/// <summary>O que acontece enquanto a resposta é gerada: pedaços de texto e, no fim, a resposta ou a falha.</summary>
public abstract record AnswerEvent
{
    /// <summary>Um pedaço do texto cru, com os marcadores como o LLM escreveu.</summary>
    public sealed record Partial(string Text) : AnswerEvent;

    public sealed record Completed(Answer Answer) : AnswerEvent;

    /// <summary>A resposta não terminou: os pedaços já enviados não valem.</summary>
    public sealed record Failed : AnswerEvent;
}
