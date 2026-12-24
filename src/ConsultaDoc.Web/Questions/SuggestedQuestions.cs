using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ConsultaDoc.Web.Security;

namespace ConsultaDoc.Web.Questions;

/// <summary>Uma pergunta sugerida como a API a devolve (<c>SuggestedQuestionResponse</c>).</summary>
public sealed record SuggestedQuestionItem(Guid Id, string Texto);

public enum SuggestionEditStatus { Saved, InvalidKey, Failed }

/// <summary>As perguntas sugeridas: a tela inicial as mostra e a gaveta as edita.</summary>
public sealed class SuggestedQuestions(HttpClient http)
{
    private const string Route = "suggested-questions";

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

    public Task<SuggestionEditStatus> AddAsync(string text, string adminKey) =>
        EditAsync(HttpMethod.Post, Route, JsonContent.Create(new { texto = text }), adminKey, async response =>
        {
            var added = (await response.Content.ReadFromJsonAsync<SuggestedQuestionItem>())!;
            return [.. Items.Where(item => item.Id != added.Id), added]; // uma consulta pode tê-la trazido antes
        });

    public Task<SuggestionEditStatus> RemoveAsync(Guid id, string adminKey) =>
        EditAsync(HttpMethod.Delete, $"{Route}/{id}", null, adminKey, _ =>
            Task.FromResult<IReadOnlyList<SuggestedQuestionItem>>([.. Items.Where(item => item.Id != id)]));

    private async Task<SuggestionEditStatus> EditAsync(
        HttpMethod method, string route, HttpContent? content, string adminKey,
        Func<HttpResponseMessage, Task<IReadOnlyList<SuggestedQuestionItem>>> itemsAfter)
    {
        try
        {
            using var request = new HttpRequestMessage(method, route) { Content = content };
            request.Headers.Add(AdminSession.HeaderName, adminKey);
            using var response = await http.SendAsync(request);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return SuggestionEditStatus.InvalidKey;
            if (!response.IsSuccessStatusCode)
                return SuggestionEditStatus.Failed;
            SetItems(await itemsAfter(response));
            return SuggestionEditStatus.Saved;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException)
        {
            return SuggestionEditStatus.Failed;
        }
    }

    private void SetItems(IReadOnlyList<SuggestedQuestionItem> items)
    {
        _version++;
        Items = items;
        Changed?.Invoke();
    }
}
