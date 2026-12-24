using System.Text.Json;

namespace ConsultaDoc.Web.Documents;

/// <summary>Os documentos da base. Consulta a API a cada 5 s enquanto houver algum em Processando.</summary>
public sealed class DocumentsState(DocumentsApi api, TimeProvider time) : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource _disposal = new();
    private int _latestLoad;
    private bool _polling;

    /// <summary><c>null</c> até a primeira consulta dar certo.</summary>
    public IReadOnlyList<DocumentItem>? Items { get; private set; }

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

    private async Task LoadAsync()
    {
        var load = ++_latestLoad;
        IReadOnlyList<DocumentItem>? loaded = null;
        try
        {
            loaded = await api.ListAsync(_disposal.Token);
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
