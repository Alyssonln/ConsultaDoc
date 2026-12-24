using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ConsultaDoc.Web.Security;
using Microsoft.AspNetCore.Components.Forms;

namespace ConsultaDoc.Web.Documents;

public enum UploadStatus { Accepted, Refused, InvalidKey }

/// <summary><paramref name="Document"/> vem quando o envio foi aceito; <paramref name="Message"/>, quando foi recusado.</summary>
public sealed record UploadOutcome(UploadStatus Status, DocumentItem? Document = null, string? Message = null);

public sealed class DocumentsApi(HttpClient http)
{
    // Os mesmos limites da API (DocumentUploader). O tamanho é conferido aqui antes, para não gastar o envio.
    public const int MaxMegabytes = 20;
    public const int MaxPages = 400;

    private const long MaxBytes = MaxMegabytes * 1024L * 1024L;

    public async Task<IReadOnlyList<DocumentItem>> ListAsync(CancellationToken ct) =>
        await http.GetFromJsonAsync<List<DocumentItem>>("documents", ct) ?? [];

    public async Task<IReadOnlyList<CollectionItem>> ListCollectionsAsync(CancellationToken ct) =>
        await http.GetFromJsonAsync<List<CollectionItem>>("collections", ct) ?? [];

    /// <summary>O endereço da API que redireciona para o PDF original no storage.</summary>
    public string PdfUrl(Guid id) => new Uri(http.BaseAddress!, $"documents/{id}/pdf").AbsoluteUri;

    public async Task<UploadOutcome> UploadAsync(IBrowserFile file, string adminKey)
    {
        if (file.Size > MaxBytes)
            return new UploadOutcome(UploadStatus.Refused, Message: $"O PDF passa do limite de {MaxMegabytes} MB.");

        await using var content = file.OpenReadStream(MaxBytes);
        using var pdf = new StreamContent(content);
        pdf.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        using var form = new MultipartFormDataContent { { pdf, "arquivo", file.Name } };
        using var request = new HttpRequestMessage(HttpMethod.Post, "documents") { Content = form };
        request.Headers.Add(AdminSession.HeaderName, adminKey);

        using var response = await http.SendAsync(request);
        if (response.IsSuccessStatusCode)
            return new UploadOutcome(UploadStatus.Accepted, await response.Content.ReadFromJsonAsync<DocumentItem>());
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return new UploadOutcome(UploadStatus.InvalidKey);
        return new UploadOutcome(UploadStatus.Refused, Message: await ReadReasonAsync(response));
    }

    private static async Task<string> ReadReasonAsync(HttpResponseMessage response)
    {
        try
        {
            if ((await response.Content.ReadFromJsonAsync<Problem>())?.Detail is { Length: > 0 } detail)
                return detail;
        }
        catch (JsonException)
        {
            // Um erro do proxy do servidor não vem em JSON.
        }
        return "Não foi possível enviar o PDF. Tente de novo.";
    }

    private sealed record Problem(string? Detail);
}
