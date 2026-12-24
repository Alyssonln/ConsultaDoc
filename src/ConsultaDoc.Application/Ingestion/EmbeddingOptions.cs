namespace ConsultaDoc.Application.Ingestion;

/// <summary>
/// O modelo de embedding. A coluna do banco tem 768 dimensões, então mudar as dimensões exige uma migração.
/// </summary>
public sealed class EmbeddingOptions
{
    public const string Section = "IA:Embedding";

    /// <summary>As dimensões da coluna <c>vector(768)</c>.</summary>
    public const int DimensoesDoBanco = 768;

    public string Endpoint { get; set; } = "https://generativelanguage.googleapis.com/v1beta/openai/";
    public string Modelo { get; set; } = "gemini-embedding-2";
    public int Dimensoes { get; set; } = DimensoesDoBanco;

    /// <summary>Vem sempre de segredos.</summary>
    public string? Chave { get; set; }
}
