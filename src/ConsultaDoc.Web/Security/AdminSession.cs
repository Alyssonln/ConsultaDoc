using System.Net;
using System.Text;
using Microsoft.JSInterop;

namespace ConsultaDoc.Web.Security;

public enum SignInResult { Ok, InvalidKey, ServerUnavailable }

/// <summary>A chave de administrador, guardada só na sessão do navegador (some ao fechar a aba).</summary>
public sealed class AdminSession(HttpClient http, IJSRuntime js)
{
    public const string HeaderName = "X-Admin-Key";
    private const string StorageKey = "consultadoc.admin-key";

    /// <summary><c>null</c> para o Visitante.</summary>
    public string? Key { get; private set; }

    public bool IsAdministrator => Key is not null;

    public event Action? Changed;

    /// <summary>Recupera a chave depois de recarregar a página. A API confere a chave a cada escrita.</summary>
    public async Task RestoreAsync()
    {
        var key = await js.InvokeAsync<string?>("sessionStorage.getItem", StorageKey);
        if (!string.IsNullOrEmpty(key))
            SetKey(key);
    }

    public async Task<SignInResult> SignInAsync(string key)
    {
        // Um cabeçalho HTTP só leva ASCII, então outra chave não pode ser a certa.
        if (!Ascii.IsValid(key) || key.Any(char.IsControl))
            return SignInResult.InvalidKey;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "admin");
            request.Headers.Add(HeaderName, key);
            using var response = await http.SendAsync(request);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return SignInResult.InvalidKey;
            if (!response.IsSuccessStatusCode)
                return SignInResult.ServerUnavailable;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return SignInResult.ServerUnavailable;
        }

        await js.InvokeVoidAsync("sessionStorage.setItem", StorageKey, key);
        SetKey(key);
        return SignInResult.Ok;
    }

    public async Task SignOutAsync()
    {
        await js.InvokeVoidAsync("sessionStorage.removeItem", StorageKey);
        SetKey(null);
    }

    private void SetKey(string? key)
    {
        Key = key;
        Changed?.Invoke();
    }
}
