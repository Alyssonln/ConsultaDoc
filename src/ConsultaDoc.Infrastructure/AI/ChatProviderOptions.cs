namespace ConsultaDoc.Infrastructure.AI;

/// <summary>O LLM que responde as perguntas, num endpoint compatível com a OpenAI.</summary>
internal sealed class ChatProviderOptions
{
    public const string Section = "IA:Chat";

    public string Endpoint { get; set; } = "https://generativelanguage.googleapis.com/v1beta/openai/";
    public string Modelo { get; set; } = "gemini-3.5-flash-lite";

    /// <summary>Vem sempre de segredos.</summary>
    public string? Chave { get; set; }
}
