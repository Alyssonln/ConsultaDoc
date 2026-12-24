using System.Text;
using System.Text.Json;

namespace ConsultaDoc.Web.Questions;

public enum QuestionPhase
{
    /// <summary>Nenhuma pergunta ainda.</summary>
    None,

    /// <summary>Enviada, sem nenhum texto.</summary>
    Searching,

    Streaming,
    Answered,
    Failed,
}

/// <summary>A pergunta atual e sua resposta. Cada pergunta substitui a anterior.</summary>
public sealed class QuestionState(QuestionsApi api, ScopeSelection scope, TimeProvider time) : IDisposable
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(60);

    private readonly CancellationTokenSource _disposal = new();
    private readonly StringBuilder _partialText = new();

    public QuestionPhase Phase { get; private set; }

    public bool InProgress => Phase is QuestionPhase.Searching or QuestionPhase.Streaming;

    /// <summary>A pergunta enviada.</summary>
    public string Question { get; private set; } = "";

    /// <summary>O nome do escopo em que ela foi feita: a seleção pode mudar depois.</summary>
    public string ScopeLabel { get; private set; } = "";

    /// <summary>O texto cru recebido até agora, em <see cref="QuestionPhase.Streaming"/>.</summary>
    public string PartialText => _partialText.ToString();

    /// <summary>Só em <see cref="QuestionPhase.Answered"/>.</summary>
    public AnswerItem? Answer { get; private set; }

    public event Action? Changed;

    /// <summary>Não faz nada com uma pergunta vazia ou enquanto outra está em andamento.</summary>
    public async Task AskAsync(string question)
    {
        if (InProgress || string.IsNullOrWhiteSpace(question))
            return;

        Question = question.Trim();
        ScopeLabel = scope.Label;
        Answer = null;
        _partialText.Clear();
        MoveTo(QuestionPhase.Searching);

        using var deadline = new CancellationTokenSource(TimeLimit, time);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, _disposal.Token);
        try
        {
            await foreach (var update in api.AskAsync(Question, scope.Current, stop.Token))
            {
                switch (update)
                {
                    case AnswerUpdate.Partial(var text):
                        _partialText.Append(text);
                        MoveTo(QuestionPhase.Streaming);
                        break;
                    case AnswerUpdate.Final(var answer):
                        Answer = answer;
                        MoveTo(QuestionPhase.Answered);
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is AnswerInterruptedException or HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            if (!_disposal.IsCancellationRequested)
                MoveTo(QuestionPhase.Failed);
        }
    }

    private void MoveTo(QuestionPhase phase)
    {
        Phase = phase;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _disposal.Cancel();
        _disposal.Dispose();
    }
}
