namespace ConsultaDoc.Application.Questions;

/// <summary>Parâmetros da busca híbrida.</summary>
public sealed class SearchOptions
{
    public const string Section = "Busca";

    /// <summary>Quantos trechos cada lado (significado e palavra-chave) leva à fusão.</summary>
    public int Candidatos { get; set; } = 30;

    /// <summary>O k do RRF: quanto maior, menos pesa estar nas primeiras posições.</summary>
    public int KDoRrf { get; set; } = 60;

    /// <summary>Quantos trechos vão ao LLM.</summary>
    public int TrechosPorPergunta { get; set; } = 8;

    /// <summary>Quantos deles podem vir de um mesmo documento, se mais de um tiver candidatos.</summary>
    public int MaximoPorDocumento { get; set; } = 5;

    /// <summary>
    /// Quantos vizinhos o índice HNSW examina por vez (<c>hnsw.ef_search</c>): mais dá mais precisão e mais demora.
    /// </summary>
    public int HnswEfSearch { get; set; } = 100;

    /// <summary>
    /// Quantos trechos o HNSW percorre, no máximo, atrás dos que estão no escopo (<c>hnsw.max_scan_tuples</c>).
    /// </summary>
    public int HnswMaxScanTuples { get; set; } = 20_000;

    public bool IsValid =>
        TrechosPorPergunta > 0
        && Candidatos >= TrechosPorPergunta
        && KDoRrf >= 0
        && MaximoPorDocumento > 0
        && HnswEfSearch is >= 1 and <= 1000 // os limites do pgvector
        && HnswMaxScanTuples > 0;
}
