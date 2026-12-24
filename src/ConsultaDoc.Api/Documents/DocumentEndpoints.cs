using ConsultaDoc.Application.Documents;
using ConsultaDoc.Domain;
using Microsoft.AspNetCore.Mvc;

namespace ConsultaDoc.Api.Documents;

/// <summary>O contrato JSON de um documento. O front tem a mesma forma em <c>DocumentItem</c>.</summary>
public sealed record DocumentResponse(Guid Id, string Titulo, string Status, int Paginas, string? Erro, Guid? ColecaoId)
{
    public static DocumentResponse From(Document document) =>
        new(document.Id, document.Title, document.Status.ToString(), document.PageCount, document.Error, document.CollectionId);
}

public static class DocumentEndpoints
{
    // Folga para os cabeçalhos do multipart em volta do arquivo.
    private const long MaxRequestBytes = DocumentUploader.MaxBytes + 1024 * 1024;

    public static void MapDocuments(this IEndpointRouteBuilder app)
    {
        app.MapGet("/documents", async (IDocumentRepository documents, CancellationToken ct) =>
            (await documents.ListAsync(ct)).Select(DocumentResponse.From));

        // O bucket precisa aceitar qualquer origem no CORS: depois do redirecionamento, o navegador manda "Origin: null".
        app.MapGet("/documents/{id:guid}/pdf", async (Guid id, IDocumentRepository documents, IPdfStorage storage, CancellationToken ct) =>
            await documents.FindAsync(id, ct) is { } document
                ? Results.Redirect(await storage.CreateDownloadUrlAsync(document.StorageKey))
                : Results.NotFound());

        app.MapPost("/documents", UploadAsync)
            .RequireAuthorization()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));

        // O front confere a chave aqui antes de entrar no modo Administrador.
        app.MapGet("/admin", () => Results.NoContent()).RequireAuthorization();
    }

    // O formulário é lido à mão para o limite de tamanho ter mensagem própria.
    private static async Task<IResult> UploadAsync(HttpRequest request, DocumentUploader uploader, CancellationToken ct)
    {
        if (request.ContentLength > MaxRequestBytes)
            return Refuse(DocumentUploader.TooLarge);
        if (!request.HasFormContentType)
            return NoFile();

        IFormFile? file;
        try
        {
            file = (await request.ReadFormAsync(ct)).Files.GetFile("arquivo");
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Refuse(DocumentUploader.TooLarge);
        }
        catch (InvalidDataException)
        {
            return NoFile();
        }
        if (file is null)
            return NoFile();

        await using var pdf = file.OpenReadStream();
        return await uploader.UploadAsync(file.FileName, pdf, ct) switch
        {
            UploadResult.Accepted(var document) => Results.Accepted(value: DocumentResponse.From(document)),
            UploadResult.Refused refused => Refuse(refused),
            var other => throw new InvalidOperationException($"Resultado de upload desconhecido: {other}."),
        };
    }

    private static IResult NoFile() => Results.Problem("Envie um arquivo PDF.", statusCode: StatusCodes.Status400BadRequest);

    private static IResult Refuse(UploadResult.Refused refused) => Results.Problem(refused.Message, statusCode: refused.Reason switch
    {
        UploadRefusal.TooLarge => StatusCodes.Status413PayloadTooLarge,
        UploadRefusal.Duplicate => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    });
}
