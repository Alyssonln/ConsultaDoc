using System.Net.Http.Json;
using System.Text.Json;
using ConsultaDoc.Web.Security;

namespace ConsultaDoc.Web.Questions;

/// <summary>Uma pergunta sugerida como a API a devolve (<c>SuggestedQuestionResponse</c>).</summary>
public sealed record SuggestedQuestionItem(Guid Id, string Texto);

/// <summary>As perguntas sugeridas: a tela inicial as mostra e a gaveta as edita.</summary>
public sealed class SuggestedQuestions(HttpClient http, AdminApi admin)
{
    private const string Route = "suggested-questions";
    private const string SaveFailed = "Não foi possível salvar as perguntas sugeridas. Tente de novo.";

    private int _version;

    /// <summary>Vazia até a primeira consulta dar certo.</summary>
    public IReadOnlyList<SuggestedQuestionItem> Items { get; private set; } = [];

    public event Action? Changed;

    /// <summary>Se a consulta falha, fica a lista anterior: sem os chips, a página ainda serve para perguntar.</summary>
    public async Task RefreshAsync()
    {
        var version = _version;
        try
        {
            var loaded = await http.GetFromJsonAsync<List<SuggestedQuestionItem>>(Route) ?? [];

            // A lista mudou durante a consulta: a resposta atrasada desfaria a edição na tela.
            if (version == _version)
                SetItems(loaded);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException)
        {
        }
    }

    /// <summary>Devolve se foi salva; quando não, o aviso já está na tela.</summary>
    public Task<bool> AddAsync(string text) =>
        admin.SaveAsync(HttpMethod.Post, Route, new { texto = text }, SaveFailed, async response =>
        {
            var added = (await response.Content.ReadFromJsonAsync<SuggestedQuestionItem>())!;
            SetItems([.. Items.Where(item => item.Id != added.Id), added]); // uma consulta pode tê-la trazido antes
        });

    public Task<bool> RemoveAsync(Guid id) =>
        admin.SaveAsync(HttpMethod.Delete, $"{Route}/{id}", null, SaveFailed, _ =>
        {
            SetItems([.. Items.Where(item => item.Id != id)]);
            return Task.CompletedTask;
        });

    private void SetItems(IReadOnlyList<SuggestedQuestionItem> items)
    {
        _version++;
        Items = items;
        Changed?.Invoke();
    }
}
