using System.Text.RegularExpressions;

namespace ConsultaDoc.Application.Ingestion;

/// <summary>O texto de uma página, já limpo. As páginas começam em 1.</summary>
public sealed record PageText(int Page, string Text);

/// <summary>Um trecho ainda sem vetor, com a página e a ordem (a partir de 0) dentro dela.</summary>
public sealed record ChunkDraft(int Page, int Order, string Text);

/// <summary>Divide uma página em trechos contíguos. É determinístico: o mesmo texto gera sempre os mesmos trechos.</summary>
public static partial class ChunkSplitter
{
    public static IReadOnlyList<ChunkDraft> Split(PageText page, ChunkingOptions options)
    {
        var text = page.Text.Trim();
        if (text.Length == 0 || text.Length < options.MinimoDaPagina)
            return [];

        // Posições em que um novo parágrafo, frase ou palavra começa.
        int[] paragraphs = [.. ParagraphStart().Matches(text).Select(m => m.Index)];
        int[] sentences = [.. SentenceStart().Matches(text).Select(m => m.Index).Union(paragraphs).Order()];
        int[] words = [.. WordStart().Matches(text).Select(m => m.Index)];

        var chunks = new List<ChunkDraft>();
        var start = 0;
        var covered = 0; // até onde o texto já está em algum trecho
        while (covered < text.Length)
        {
            var end = FindEnd(start, covered);
            if (text.Length - end < options.MinimoDoResto)
                end = text.Length;

            chunks.Add(new ChunkDraft(page.Page, chunks.Count, text[start..end].Trim()));
            covered = end;
            start = OverlapStart(start, end);
        }
        return chunks;

        int FindEnd(int from, int alreadyCovered)
        {
            var limit = from + options.TamanhoMaximo;
            if (limit >= text.Length)
                return text.Length;

            // Um parágrafo ou frase que termina cedo demais deixaria um trecho minúsculo: tenta o corte seguinte.
            var earliest = Math.Max(alreadyCovered + 1, from + options.MinimoDoResto);
            return LastCut(paragraphs, earliest)
                ?? LastCut(sentences, earliest)
                ?? LastCut(words, alreadyCovered + 1)
                ?? HardCut(limit, alreadyCovered);

            // O espaço antes do corte é aparado, então não conta no tamanho.
            int? LastCut(int[] cuts, int min)
            {
                for (var i = cuts.Length - 1; i >= 0 && cuts[i] >= min; i--)
                    if (text.AsSpan(from, cuts[i] - from).TrimEnd().Length <= options.TamanhoMaximo)
                        return cuts[i];
                return null;
            }
        }

        // Só para uma "palavra" maior que o máximo; não separa um par substituto (emoji, por exemplo).
        int HardCut(int limit, int alreadyCovered)
        {
            var cut = Math.Max(limit, alreadyCovered + 1); // sempre avança
            return cut < text.Length && char.IsHighSurrogate(text[cut - 1]) ? cut + 1 : cut;
        }

        int OverlapStart(int from, int end)
        {
            var contentEnd = text.AsSpan(0, end).TrimEnd().Length;
            foreach (var sentence in sentences)
                if (sentence > from && sentence < contentEnd && contentEnd - sentence <= options.SobreposicaoMaxima)
                    return sentence;
            return end;
        }
    }

    [GeneratedRegex(@"(?<=\n\n)\S")]
    private static partial Regex ParagraphStart();

    // Pontuação final seguida de espaço e de algo que inicia frase. Número não inicia: "art. 5" é uma frase só.
    [GeneratedRegex(@"(?<=[.!?…][""'”’»)\]]*\s+)[\p{Lu}""'“‘«(\[¿¡•–—]")]
    private static partial Regex SentenceStart();

    [GeneratedRegex(@"(?<=\s)\S")]
    private static partial Regex WordStart();
}
