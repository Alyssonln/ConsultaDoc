namespace ConsultaDoc.Domain;

/// <summary>Pergunta sugerida: uma pergunta pronta que o Administrador oferece ao Visitante na tela inicial.</summary>
public sealed class SuggestedQuestion
{
    private SuggestedQuestion() { } // EF Core

    public SuggestedQuestion(string text, DateTimeOffset createdAt)
    {
        Id = Guid.CreateVersion7(createdAt);
        Text = text;
    }

    /// <summary>UUID v7: a ordem dos ids é a ordem de criação, com precisão de milissegundo.</summary>
    public Guid Id { get; private set; }

    public string Text { get; private set; } = "";
}
