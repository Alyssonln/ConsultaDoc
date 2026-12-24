namespace ConsultaDoc.Domain;

/// <summary>Trecho: um pedaço contíguo do texto de uma página de um documento, com seu vetor. É a unidade de busca.</summary>
public sealed class Chunk
{
    private Chunk() { } // EF Core

    public Chunk(Guid documentId, int page, int order, string text, float[] embedding)
    {
        Id = Guid.CreateVersion7();
        DocumentId = documentId;
        Page = page;
        Order = order;
        Text = text;
        Embedding = embedding;
    }

    public Guid Id { get; private set; }
    public Guid DocumentId { get; private set; }

    /// <summary>A partir de 1.</summary>
    public int Page { get; private set; }

    /// <summary>A posição dentro da página, a partir de 0.</summary>
    public int Order { get; private set; }

    public string Text { get; private set; } = "";
    public float[] Embedding { get; private set; } = [];
}
