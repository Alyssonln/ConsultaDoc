using System.Text.Json;
using ConsultaDoc.Web.Security;

namespace ConsultaDoc.Web.Documents;

/// <summary>Os documentos da base e suas coleções. Consulta a API a cada 5 s enquanto houver algum em Processando.</summary>
public sealed class DocumentsState(DocumentsApi api, AdminApi admin, TimeProvider time) : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource _disposal = new();
    private int _latestLoad;
    private bool _polling;

    /// <summary><c>null</c> até a primeira consulta dar certo.</summary>
    public IReadOnlyList<DocumentItem>? Items { get; private set; }

    /// <summary>Em ordem alfabética. Vem na mesma consulta que <see cref="Items"/>.</summary>
    public IReadOnlyList<CollectionItem> Collections { get; private set; } = [];

    /// <summary>A última consulta falhou.</summary>
    public bool LoadFailed { get; private set; }

    public event Action? Changed;

    /// <summary>Um documento que estava em Processando ficou Pronto ou deu Erro.</summary>
    public event Action<DocumentItem>? Finished;

    public async Task RefreshAsync()
    {
        await LoadAsync();
        if (!_polling)
            _ = PollWhileProcessingAsync();
    }

    /// <summary>
    /// Mostra o documento recém-enviado e passa a acompanhá-lo. Sem isso, um documento que termina
    /// antes da consulta seguinte nunca seria visto em Processando, e <see cref="Finished"/> não dispararia.
    /// </summary>
    public Task TrackUploadAsync(DocumentItem document)
    {
        Items = [document, .. (Items ?? []).Where(d => d.Id != document.Id)];
        Changed?.Invoke();
        return RefreshAsync();
    }

    public Task CreateCollectionAsync(string name) =>
        EditAsync(HttpMethod.Post, "collections", new { nome = name }, "Não foi possível criar a coleção. Tente de novo.");

    public Task RenameCollectionAsync(Guid id, string name) =>
        EditAsync(HttpMethod.Put, $"collections/{id}", new { nome = name }, "Não foi possível renomear a coleção. Tente de novo.");

    /// <summary>Os documentos dela ficam sem coleção.</summary>
    public Task DeleteCollectionAsync(Guid id) =>
        EditAsync(HttpMethod.Delete, $"collections/{id}", null, "Não foi possível excluir a coleção. Tente de novo.");

    /// <summary>Com <paramref name="collectionId"/> nulo, o documento fica sem coleção.</summary>
    public Task MoveToCollectionAsync(Guid documentId, Guid? collectionId) =>
        EditAsync(HttpMethod.Put, $"documents/{documentId}/collection", new { colecaoId = collectionId }, "Não foi possível mover o documento. Tente de novo.");

    private async Task EditAsync(HttpMethod method, string route, object? body, string failure)
    {
        await admin.SaveAsync(method, route, body, failure);

        // Mesmo recusada: a coleção ou o documento pode ter sido excluído em outra aba.
        await RefreshAsync();
    }

    private async Task LoadAsync()
    {
        var load = ++_latestLoad;
        IReadOnlyList<DocumentItem>? loaded = null;
        var collections = Collections;
        try
        {
            var (documentsLoad, collectionsLoad) = (api.ListAsync(_disposal.Token), api.ListCollectionsAsync(_disposal.Token));
            await Task.WhenAll(documentsLoad, collectionsLoad);
            (loaded, collections) = (await documentsLoad, await collectionsLoad);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException)
        {
            // Fica como LoadFailed, abaixo.
        }

        // Só vale a consulta mais recente: a resposta atrasada de uma antiga apagaria um documento recém-enviado.
        if (load != _latestLoad || _disposal.IsCancellationRequested)
            return;

        var processing = (Items ?? []).Where(d => d.Status == DocumentStatus.Processando).Select(d => d.Id).ToHashSet();
        Items = loaded ?? Items;
        Collections = collections;
        LoadFailed = loaded is null;
        Changed?.Invoke();

        foreach (var document in loaded ?? [])
            if (document.Status != DocumentStatus.Processando && processing.Contains(document.Id))
                Finished?.Invoke(document);
    }

    private async Task PollWhileProcessingAsync()
    {
        _polling = true;
        try
        {
            while (Items?.Any(d => d.Status == DocumentStatus.Processando) == true)
            {
                await Task.Delay(PollInterval, time, _disposal.Token);
                await LoadAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // A página saiu.
        }
        finally
        {
            _polling = false;
        }
    }

    public void Dispose()
    {
        _disposal.Cancel();
        _disposal.Dispose();
    }
}
