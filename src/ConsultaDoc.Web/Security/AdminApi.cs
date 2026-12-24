using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MudBlazor;

namespace ConsultaDoc.Web.Security;

/// <summary>As edições do Administrador: envia a chave e avisa na tela quando algo dá errado.</summary>
public sealed class AdminApi(HttpClient http, AdminSession session, ISnackbar snackbar)
{
    /// <summary>
    /// Devolve se a edição foi salva. Quando não, o Administrador já foi avisado: com <paramref name="failure"/>,
    /// ou de que a chave não vale mais, ao sair do modo Administrador.
    /// </summary>
    public async Task<bool> SaveAsync(
        HttpMethod method, string route, object? body, string failure, Func<HttpResponseMessage, Task>? onSaved = null)
    {
        if (session.Key is not { } key)
            return false;

        try
        {
            using var request = new HttpRequestMessage(method, route) { Content = body is null ? null : JsonContent.Create(body) };
            request.Headers.Add(AdminSession.HeaderName, key);
            using var response = await http.SendAsync(request);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await RejectKeyAsync();
                return false;
            }
            if (response.IsSuccessStatusCode)
            {
                if (onSaved is not null)
                    await onSaved(response);
                return true;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException)
        {
            // Avisa abaixo.
        }

        snackbar.Add(failure, Severity.Error);
        return false;
    }

    /// <summary>A API recusou a chave: avisa e sai do modo Administrador.</summary>
    public Task RejectKeyAsync()
    {
        snackbar.Add("Chave de administrador inválida. Entre de novo.", Severity.Error);
        return session.SignOutAsync();
    }
}
