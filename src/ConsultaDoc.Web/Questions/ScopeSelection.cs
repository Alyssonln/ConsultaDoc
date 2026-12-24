using System.Text.Json.Serialization;
using ConsultaDoc.Web.Documents;

namespace ConsultaDoc.Web.Questions;

[JsonConverter(typeof(JsonStringEnumConverter<ScopeKind>))]
public enum ScopeKind { Todos, Colecao, Documento }

/// <summary>O escopo como a API o recebe (<c>ScopeRequest</c>).</summary>
public sealed record ScopeItem(ScopeKind Tipo, Guid? Id = null)
{
    public static readonly ScopeItem All = new(ScopeKind.Todos);

    public static ScopeItem For(CollectionItem collection) => new(ScopeKind.Colecao, collection.Id);

    public static ScopeItem For(DocumentItem document) => new(ScopeKind.Documento, document.Id);
}

/// <summary>O escopo da próxima pergunta, escolhido na caixa de pergunta ou na gaveta.</summary>
public sealed class ScopeSelection : IDisposable
{
    private const string AllLabel = "Todos os documentos";

    private readonly DocumentsState _documents;

    public ScopeSelection(DocumentsState documents)
    {
        _documents = documents;
        _documents.Changed += ForgetRemoved;
    }

    public ScopeItem Current { get; private set; } = ScopeItem.All;

    public string Label => NameOf(Current) ?? AllLabel;

    public event Action? Changed;

    public void Select(ScopeItem scope)
    {
        Current = scope;
        Changed?.Invoke();
    }

    // O alvo escolhido pode sair da base, aqui ou em outra aba.
    private void ForgetRemoved()
    {
        if (_documents.Items is not null && NameOf(Current) is null)
            Select(ScopeItem.All);
    }

    private string? NameOf(ScopeItem scope) => scope.Tipo switch
    {
        ScopeKind.Colecao => _documents.Collections.FirstOrDefault(c => c.Id == scope.Id)?.Nome,
        ScopeKind.Documento => _documents.Items?.FirstOrDefault(d => d.Id == scope.Id)?.Titulo,
        _ => AllLabel,
    };

    public void Dispose() => _documents.Changed -= ForgetRemoved;
}
