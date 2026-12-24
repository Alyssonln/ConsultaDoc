using System.Text;
using Microsoft.Extensions.AI;

namespace ConsultaDoc.Application.Questions;

/// <summary>O pedido ao LLM: as instruções e os trechos numerados a partir de [1], com a pergunta no fim.</summary>
internal static class AnswerPrompt
{
    private const string Instructions = """
        Você responde perguntas sobre os documentos de uma base de conhecimento.

        - Use só as informações dos trechos numerados. Não complete com conhecimento próprio.
        - Responda sempre em português, mesmo que os trechos ou a pergunta estejam em outro idioma.
        - No fim de cada frase, marque o número do trecho que a sustenta, assim: "O prazo é de 30 dias [3]."
          Se mais de um trecho a sustenta, use um marcador para cada: [1][4].
        - Números entre colchetes dentro do texto de um trecho são referências do próprio documento. Não os copie.
        - Formate só com parágrafos, listas e negrito. Não use títulos, tabelas, links nem HTML.
        """;

    public static IReadOnlyList<ChatMessage> Build(string question, IReadOnlyList<FoundChunk> chunks)
    {
        var user = new StringBuilder("Trechos:\n\n");
        for (var i = 0; i < chunks.Count; i++)
            user.Append($"[{i + 1}] ({chunks[i].DocumentTitle}, página {chunks[i].Page})\n{chunks[i].Text}\n\n");
        user.Append($"Pergunta: {question}");

        return [new ChatMessage(ChatRole.System, Instructions), new ChatMessage(ChatRole.User, user.ToString())];
    }
}
