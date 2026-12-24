using System.Security.Cryptography;
using ConsultaDoc.Application.Ingestion;
using ConsultaDoc.Domain;

namespace ConsultaDoc.Application.Documents;

public enum UploadRefusal { InvalidPdf, TooLarge, Duplicate }

/// <summary>O documento criado, ou o motivo da recusa com a mensagem para o Administrador.</summary>
public abstract record UploadResult
{
    public sealed record Accepted(Document Document) : UploadResult;

    public sealed record Refused(UploadRefusal Reason, string Message) : UploadResult;
}

/// <summary>Valida o PDF na hora, guarda o original e põe o documento na fila de ingestão.</summary>
public sealed class DocumentUploader(
    IDocumentRepository documents, IPdfStorage storage, IPdfReader reader, IngestionQueue queue, TimeProvider time)
{
    public const int MaxMegabytes = 20;
    public const long MaxBytes = MaxMegabytes * 1024L * 1024L;
    public const int MaxPages = 400;

    public static readonly UploadResult.Refused TooLarge =
        new(UploadRefusal.TooLarge, $"O PDF passa do limite de {MaxMegabytes} MB.");

    public async Task<UploadResult> UploadAsync(string fileName, Stream file, CancellationToken ct)
    {
        if (file.Length > MaxBytes)
            return TooLarge;

        var sha256 = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, ct));
        if (await documents.FindByHashAsync(sha256, ct) is { } existing)
            return Duplicate(existing);

        file.Position = 0;
        var pdf = reader.Inspect(file);
        if (pdf.Condition == PdfCondition.PasswordProtected)
            return Invalid("O PDF está protegido por senha.");
        if (pdf.Condition == PdfCondition.NotPdf)
            return Invalid("O arquivo não é um PDF válido.");
        if (pdf.PageCount > MaxPages)
            return Invalid($"O PDF tem {pdf.PageCount} páginas; o limite é {MaxPages}.");

        var document = Document.Create(TitleFrom(fileName), pdf.PageCount, sha256, time.GetUtcNow());
        file.Position = 0;
        await storage.SaveAsync(document.StorageKey, file, ct);

        // Daqui em diante a desistência do cliente não interrompe: deixaria um PDF órfão ou um documento fora da fila.
        bool added;
        try
        {
            added = await documents.TryAddAsync(document, CancellationToken.None);
        }
        catch
        {
            await storage.DeleteAsync(document.StorageKey, CancellationToken.None);
            throw;
        }
        if (!added)
        {
            // O mesmo arquivo chegou ao mesmo tempo por outra requisição.
            await storage.DeleteAsync(document.StorageKey, CancellationToken.None);
            return Duplicate(await documents.FindByHashAsync(sha256, CancellationToken.None));
        }

        queue.Enqueue(document.Id);
        return new UploadResult.Accepted(document);
    }

    private static string TitleFrom(string fileName)
    {
        var title = Path.GetFileNameWithoutExtension(fileName).Trim();
        return title.Length > 0 ? title : "Documento sem nome";
    }

    private static UploadResult.Refused Invalid(string message) => new(UploadRefusal.InvalidPdf, message);

    private static UploadResult.Refused Duplicate(Document? existing) =>
        new(UploadRefusal.Duplicate, $"Este PDF já está na base: {existing?.Title}");
}
