using System.Text;
using System.Text.RegularExpressions;

namespace ConsultaDoc.Application.Ingestion;

/// <summary>Limpa o texto extraído de uma página. Cabeçalhos e rodapés ficam. Linha em branco separa parágrafos.</summary>
public static partial class PageTextCleaner
{
    public static string Clean(string rawText)
    {
        var text = RemoveInvalidCharacters(rawText).Normalize(NormalizationForm.FormKC);
        text = LineEndHyphenation().Replace(text, "");
        text = RepeatedSpaces().Replace(text, " ");
        text = SpacesAroundLineBreak().Replace(text, "\n");
        text = RepeatedBlankLines().Replace(text, "\n\n");
        return text.Trim();
    }

    // PDFs com mapeamento de letras ruim produzem \0 (recusado pelo Postgres) e surrogates soltos (recusados pelo Normalize).
    private static string RemoveInvalidCharacters(string text)
    {
        var valid = new StringBuilder(text.Length);
        foreach (var rune in text.ReplaceLineEndings("\n").EnumerateRunes())
        {
            if (rune == Rune.ReplacementChar || (Rune.IsControl(rune) && rune.Value is not ('\n' or '\t')))
                continue;
            valid.Append(rune);
        }
        return valid.ToString();
    }

    // U+2010 é o hífen tipográfico; U+00AD, o hífen opcional.
    [GeneratedRegex(@"(?<=\p{L})[-\u2010\u00AD][ \t]*\n[ \t]*(?=\p{Ll})")]
    private static partial Regex LineEndHyphenation();

    [GeneratedRegex(@"[^\S\n]+")]
    private static partial Regex RepeatedSpaces();

    [GeneratedRegex(@" ?\n ?")]
    private static partial Regex SpacesAroundLineBreak();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex RepeatedBlankLines();
}
