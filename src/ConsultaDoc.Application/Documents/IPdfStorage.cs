namespace ConsultaDoc.Application.Documents;

/// <summary>Guarda os PDFs originais.</summary>
public interface IPdfStorage
{
    Task SaveAsync(string key, Stream pdf, CancellationToken ct);

    /// <summary>Um stream com busca (seek), que quem chama descarta.</summary>
    Task<Stream> OpenAsync(string key, CancellationToken ct);

    Task DeleteAsync(string key, CancellationToken ct);
}
