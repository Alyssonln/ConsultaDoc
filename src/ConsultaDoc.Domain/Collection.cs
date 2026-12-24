namespace ConsultaDoc.Domain;

/// <summary>Coleção: um agrupamento de documentos por assunto. Um documento pertence a no máximo uma.</summary>
public sealed class Collection
{
    private Collection() { } // EF Core

    public Collection(string name)
    {
        Id = Guid.CreateVersion7();
        Name = name;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
}
