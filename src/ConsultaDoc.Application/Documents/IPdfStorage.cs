namespace ConsultaDoc.Application.Documents;

/// <summary>Guarda os PDFs originais.</summary>
public interface IPdfStorage
{
    Task SaveAsync(string key, Stream pdf, CancellationToken ct);

    /// <summary>Um stream com busca (seek), que quem chama descarta.</summary>
    Task<Stream> OpenAsync(string key, CancellationToken ct);

    /// <summary>Uma URL nova, que vale por pouco tempo, para o navegador baixar o PDF direto do storage.</summary>
    Task<string> CreateDownloadUrlAsync(string key);

    Task DeleteAsync(string key, CancellationToken ct);
}
