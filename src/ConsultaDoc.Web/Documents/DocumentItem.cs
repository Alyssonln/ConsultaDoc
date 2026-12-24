using System.Text.Json.Serialization;

namespace ConsultaDoc.Web.Documents;

[JsonConverter(typeof(JsonStringEnumConverter<DocumentStatus>))]
public enum DocumentStatus { Processando, Pronto, Erro }

/// <summary>Um documento como a API o devolve (<c>DocumentResponse</c>).</summary>
public sealed record DocumentItem(Guid Id, string Titulo, DocumentStatus Status, int Paginas, string? Erro);
