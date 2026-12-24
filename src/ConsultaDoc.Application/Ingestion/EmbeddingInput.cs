namespace ConsultaDoc.Application.Ingestion;

/// <summary>
/// O gemini-embedding-2 não tem o parâmetro task_type: a tarefa vai no próprio texto, num formato para o documento
/// e outro para a consulta. Os dois formam um par: mudar um exige rever o outro.
/// </summary>
public static class EmbeddingInput
{
    public static string ForDocument(string title, string text) => $"title: {title} | text: {text}";

    public static string ForQuery(string question) => $"task: search result | query: {question}";
}
