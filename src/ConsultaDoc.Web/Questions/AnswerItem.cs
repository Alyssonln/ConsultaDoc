namespace ConsultaDoc.Web.Questions;

public sealed record CitationItem(int Numero, Guid DocumentoId, string TituloDocumento, int Pagina, string TextoTrecho);

/// <summary>A resposta terminada, como a API a devolve no evento <c>final</c> (<c>AnswerResponse</c>).</summary>
public sealed record AnswerItem(
    string Texto, IReadOnlyList<CitationItem> Citacoes, string? Modelo, long? TokensEntrada, long? TokensSaida, long LatenciaMs);
