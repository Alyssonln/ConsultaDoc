namespace ConsultaDoc.Domain;

/// <summary>Um arquivo PDF com texto enviado à base. O PDF original fica no storage.</summary>
public sealed class Document
{
    private Document() { } // EF Core

    public Guid Id { get; private set; }
    public string Title { get; private set; } = "";
    public DocumentStatus Status { get; private set; }

    /// <summary>O motivo, quando o status é <see cref="DocumentStatus.Erro"/>.</summary>
    public string? Error { get; private set; }

    public int PageCount { get; private set; }

    /// <summary>SHA-256 do arquivo em hexadecimal. É único: recusa duplicatas.</summary>
    public string Sha256 { get; private set; } = "";

    public string StorageKey { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary><c>null</c>: sem coleção.</summary>
    public Guid? CollectionId { get; private set; }

    /// <summary>O modelo que gerou os vetores. Vetores de modelos diferentes nunca se misturam numa busca.</summary>
    public string? EmbeddingModel { get; private set; }

    public int? EmbeddingDimensions { get; private set; }

    public static string StorageKeyFor(Guid id) => $"{id}.pdf";

    /// <summary>Um documento recém-enviado nasce Processando.</summary>
    public static Document Create(string title, int pageCount, string sha256, DateTimeOffset createdAt)
    {
        var id = Guid.CreateVersion7(createdAt);
        return new Document
        {
            Id = id,
            Title = title,
            Status = DocumentStatus.Processando,
            PageCount = pageCount,
            Sha256 = sha256,
            StorageKey = StorageKeyFor(id),
            CreatedAt = createdAt,
        };
    }

    public void MarkReady(string embeddingModel, int embeddingDimensions)
    {
        Status = DocumentStatus.Pronto;
        Error = null;
        EmbeddingModel = embeddingModel;
        EmbeddingDimensions = embeddingDimensions;
    }

    public void MarkFailed(string reason)
    {
        Status = DocumentStatus.Erro;
        Error = reason;
        EmbeddingModel = null;
        EmbeddingDimensions = null;
    }
}
