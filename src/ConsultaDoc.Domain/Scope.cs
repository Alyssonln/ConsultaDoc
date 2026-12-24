namespace ConsultaDoc.Domain;

/// <summary>Escopo: o alvo de uma pergunta.</summary>
public abstract record Scope
{
    public sealed record AllDocuments : Scope;

    public sealed record OneCollection(Guid Id) : Scope;

    public sealed record OneDocument(Guid Id) : Scope;
}
