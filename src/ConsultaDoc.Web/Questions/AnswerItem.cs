using System.Text.Json.Serialization;

namespace ConsultaDoc.Web.Questions;

public sealed record CitationItem(int Numero, Guid DocumentoId, string TituloDocumento, int Pagina, string TextoTrecho);

[JsonConverter(typeof(JsonStringEnumConverter<AnswerStatus>))]
public enum AnswerStatus { Respondida, SemDocumentos }

/// <summary>A resposta terminada, como a API a devolve no evento <c>final</c> (<c>AnswerResponse</c>).</summary>
public sealed record AnswerItem(
    AnswerStatus Status, string Texto, IReadOnlyList<CitationItem> Citacoes, string? Modelo, long? TokensEntrada, long? TokensSaida, long LatenciaMs);
