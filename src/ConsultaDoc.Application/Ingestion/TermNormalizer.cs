using System.Text;
using System.Text.RegularExpressions;

namespace ConsultaDoc.Application.Ingestion;

/// <summary>
/// Escreve siglas e números de artigo de um jeito só, para a busca por palavra-chave: "art. 5º" vira "artigo 5" e
/// "NR-12" vira "nr12". Vale igualmente para o trecho e para a pergunta: mudar uma regra exige normalizar de novo os
/// trechos já gravados.
/// </summary>
public static partial class TermNormalizer
{
    private const string NotCommonWord = @"(?!(?i:DE|D[AO]S?|EM|N[AO]S?|AOS?|ATÉ|POR|COM|SEM|QUE|OU|LEI|ITEM|ANEXO|PARTE|NOTA|ANO|MÊS)\s)";

    public static string Normalize(string text)
    {
        // O trecho já passou por NFKC, que troca "º" por "o" e "ª" por "a". Aqui a pergunta fica igual.
        text = text.Normalize(NormalizationForm.FormKC);
        text = text.Replace('/', ' '); // "NR-10/NR-12" e "8.666/93" seriam um termo só, lido como nome de arquivo
        text = NumberSign().Replace(text, "");
        text = ArticleAbbreviation().Replace(text, "artigo ");
        text = Acronym().Replace(text, "${sigla}${numero}");
        return Ordinal().Replace(text, "$1").ToLowerInvariant(); // só no fim: as maiúsculas revelam as siglas
    }

    /// <summary>
    /// A pergunta ganha também a forma junta de cada palavra curta seguida de número: "iso 9001" acrescenta "iso9001".
    /// Em minúsculas não dá para saber se é uma sigla, e um termo a mais não atrapalha, porque basta um casar.
    /// </summary>
    public static string NormalizeQuestion(string question)
    {
        var normalized = Normalize(question);
        return string.Join(' ', ShortWordAndNumber().Matches(normalized)
            .Select(match => match.Groups[1].Value + match.Groups[2].Value).Prepend(normalized));
    }

    /// <summary>
    /// Os códigos de um texto já normalizado: termos com letras e números, como "nr12". São raros, então dizem mais sobre
    /// o trecho procurado do que o resto da pergunta.
    /// </summary>
    public static IReadOnlyList<string> FindCodes(string normalized) => [.. Code().Matches(normalized).Select(match => match.Value)];

    // "nº", "n.º" e "n°". Também apaga o "no" de "no 5", que a busca já descarta por ser palavra vazia.
    [GeneratedRegex(@"\b[nN]\.?[oO°]\.?\s*(?=[0-9])")]
    private static partial Regex NumberSign();

    // Sem o ponto, só antes de um número: "art" também é palavra em inglês.
    [GeneratedRegex(@"\b[aA][rR][tT][sS]?(?:\.\s*|\s+(?=[0-9]))")]
    private static partial Regex ArticleAbbreviation();

    // Com hífen, qualquer palavra curta. Com espaço, só o que parece sigla: letras maiúsculas ou sem vogais ("nr 12"),
    // menos as palavras comuns que aparecem assim em títulos ("EM 2024", "LEI 8.666").
    [GeneratedRegex(
        @"\b(?:(?<sigla>\p{L}{2,5})[-\u2010-\u2013\u2212]\s?" +
        "|" + NotCommonWord +
        @"(?<sigla>\p{Lu}{2,5}|[b-df-hj-np-tv-zB-DF-HJ-NP-TV-Z]{2,5})\s(?:[-\u2010-\u2013\u2212]\s)?)(?<numero>[0-9]+)")]
    private static partial Regex Acronym();

    [GeneratedRegex(@"\b([0-9]+)[oOaA]\b")]
    private static partial Regex Ordinal();

    [GeneratedRegex(@"\b(?:\p{L}+[0-9]|[0-9]+\p{L})[\p{L}0-9]*\b")]
    private static partial Regex Code();

    [GeneratedRegex(@"\b" + NotCommonWord + @"(\p{L}{2,5})\s([0-9]+)\b")]
    private static partial Regex ShortWordAndNumber();
}
