using System.Globalization;
using System.Text;

namespace ConsultaDoc.Web.Pdf;

/// <summary>Uma parte do pedaço de texto <paramref name="Item"/> da página, de <paramref name="Start"/> até antes de <paramref name="End"/>.</summary>
public readonly record struct HighlightRange(int Item, int Start, int End);

/// <summary>
/// Acha um trecho no texto da página. Os dois não são iguais: a ingestão normaliza os caracteres, junta a hifenização, muda os espaços e pode
/// ler os blocos em outra ordem. Por isso compara só letras e dígitos, em janelas que cabem em quase qualquer bloco.
/// </summary>
public static class PdfHighlighter
{
    // Longa o bastante para não casar por acaso (3 ou 4 palavras).
    private const int WindowLength = 20;

    public static IReadOnlyList<HighlightRange> Find(IReadOnlyList<string> pageItems, string chunkText)
    {
        var chunk = string.Concat(chunkText.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant));
        if (chunk.Length == 0)
            return [];

        var length = Math.Min(WindowLength, chunk.Length);
        var windows = Enumerable.Range(0, chunk.Length - length + 1).Select(i => chunk.Substring(i, length)).ToHashSet();

        // Cada letra da página, já normalizada, e de onde ela veio.
        var letters = new StringBuilder();
        var origins = new List<HighlightRange>();
        for (var item = 0; item < pageItems.Count; item++)
        {
            var elements = StringInfo.GetTextElementEnumerator(pageItems[item]);
            while (elements.MoveNext())
            {
                var element = elements.GetTextElement();
                var origin = new HighlightRange(item, elements.ElementIndex, elements.ElementIndex + element.Length);
                foreach (var letter in element.Normalize(NormalizationForm.FormC).Where(char.IsLetterOrDigit))
                {
                    letters.Append(Normalize(letter));
                    origins.Add(origin);
                }
            }
        }
        var page = letters.ToString();

        var ranges = new List<HighlightRange>();
        var coveredUntil = 0;
        for (var i = 0; i < page.Length; i++)
        {
            if (i + length <= page.Length && windows.Contains(page.Substring(i, length)))
                coveredUntil = i + length;
            if (i >= coveredUntil)
                continue;

            // Continua a parte anterior se a letra anterior também foi coberta, no mesmo pedaço.
            var origin = origins[i];
            if (ranges.Count > 0 && ranges[^1] is var last && last.Item == origin.Item && last.End == origins[i - 1].End)
                ranges[^1] = last with { End = origin.End };
            else
                ranges.Add(origin);
        }
        return ranges;
    }

    // A ingestão usa a forma KC, que o .NET não tem no navegador. As ligaduras o PDF.js já desfaz; faltam os ordinais.
    private static char Normalize(char letter) => letter switch
    {
        'º' => 'o',
        'ª' => 'a',
        _ => char.ToLowerInvariant(letter),
    };
}
