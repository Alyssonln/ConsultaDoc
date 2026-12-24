using System.Text.RegularExpressions;

namespace ConsultaDoc.Application.Questions;

/// <summary>
/// O texto definitivo da resposta. <paramref name="CitedSources"/> traz os números originais (a partir de 1)
/// dos trechos citados: o primeiro é o novo [1], o segundo é o novo [2], e assim por diante.
/// </summary>
public sealed record ResolvedText(string Text, IReadOnlyList<int> CitedSources);

/// <summary>Os marcadores [n] que o LLM põe no texto para apontar os trechos que recebeu.</summary>
public static partial class CitationMarkers
{
    /// <summary>Remove os marcadores que não apontam para um trecho enviado e renumera os demais pela primeira aparição.</summary>
    public static ResolvedText Resolve(string rawText, int sourceCount)
    {
        var cited = new List<int>();
        var text = Marker().Replace(rawText, marker =>
        {
            var numbers = marker.Groups["numbers"].Value.Split(',')
                .Select(number => int.TryParse(number, out var source) ? source : 0)
                .Where(source => source >= 1 && source <= sourceCount)
                .Select(Renumber)
                .Distinct()
                .ToList();

            // Sem número válido, o marcador some com o espaço que o separava do texto.
            return numbers.Count == 0
                ? marker.Groups["indent"].Value
                : marker.Groups["indent"].Value + marker.Groups["before"].Value
                    + string.Concat(numbers.Select(number => $"[{number}]")) + marker.Groups["after"].Value;
        });
        return new ResolvedText(text.Trim(), cited);

        int Renumber(int source)
        {
            if (!cited.Contains(source))
                cited.Add(source);
            return cited.IndexOf(source) + 1;
        }
    }

    // No começo da linha, o espaço que separa o marcador do texto vem depois dele; no resto, vem antes.
    // O LLM às vezes junta vários números: [1, 3].
    [GeneratedRegex(@"(?:(?<indent>^[ \t]*)\[(?<numbers>[0-9]+(?: *, *[0-9]+)*)\](?<after>[ \t]*)|(?<before>[ \t]*)\[(?<numbers>[0-9]+(?: *, *[0-9]+)*)\])", RegexOptions.Multiline)]
    private static partial Regex Marker();
}
