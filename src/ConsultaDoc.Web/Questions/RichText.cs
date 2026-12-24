using System.Text.RegularExpressions;

namespace ConsultaDoc.Web.Questions;

/// <summary>Um pedaço de linha. <paramref name="Citation"/> é o n de um marcador [n].</summary>
public sealed record TextRun(string Text, int? Citation = null);

/// <summary>Uma parte da linha, toda em negrito ou toda normal.</summary>
public sealed record TextSpan(bool Bold, IReadOnlyList<TextRun> Runs);

public enum BlockKind { Paragraph, BulletList, NumberedList }

/// <summary>Um parágrafo (um item só) ou uma lista. <paramref name="Start"/> é o primeiro número da lista numerada.</summary>
public sealed record TextBlock(BlockKind Kind, int Start, IReadOnlyList<IReadOnlyList<TextSpan>> Items);

/// <summary>
/// O Markdown limitado das respostas: parágrafos, listas e negrito, com os marcadores de citação.
/// Só separa o texto; o resto, HTML incluído, continua texto comum.
/// </summary>
public static partial class RichText
{
    public static IReadOnlyList<TextBlock> Parse(string text)
    {
        var blocks = new List<(BlockKind Kind, int Start, List<string> Items)>();
        var afterBlankLine = true;
        foreach (var line in text.Split('\n').Select(l => l.Trim()))
        {
            if (line.Length == 0)
            {
                afterBlankLine = true;
                continue;
            }

            if (ListItem().Match(line) is { Success: true } item)
            {
                var numbered = item.Groups["number"].Success;
                var kind = numbered ? BlockKind.NumberedList : BlockKind.BulletList;
                // Uma linha em branco entre os itens não começa outra lista.
                if (blocks.Count == 0 || blocks[^1].Kind != kind)
                    blocks.Add((kind, numbered ? int.Parse(item.Groups["number"].Value) : 1, []));
                blocks[^1].Items.Add(item.Groups["text"].Value);
            }
            else if (afterBlankLine)
            {
                blocks.Add((BlockKind.Paragraph, 1, [line]));
            }
            else
            {
                // Continuação do parágrafo ou do item de cima.
                blocks[^1].Items[^1] += " " + line;
            }
            afterBlankLine = false;
        }
        return [.. blocks.Select(block => new TextBlock(block.Kind, block.Start, [.. block.Items.Select(ParseLine)]))];
    }

    private static IReadOnlyList<TextSpan> ParseLine(string line)
    {
        // Com um grupo de captura, o Split intercala: normal, negrito, normal, negrito…
        var parts = Bold().Split(line);
        return [.. parts.Select((part, i) => new TextSpan(i % 2 == 1, ParseRuns(part))).Where(span => span.Runs.Count > 0)];
    }

    private static IReadOnlyList<TextRun> ParseRuns(string text) =>
        [.. Marker().Split(text).Where(part => part.Length > 0).Select(part =>
            Marker().IsMatch(part) ? new TextRun(part, int.Parse(part[1..^1])) : new TextRun(part))];

    [GeneratedRegex(@"^(?:[-*•]|(?<number>[0-9]{1,3})[.)])\s+(?<text>.+)$")]
    private static partial Regex ListItem();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Bold();

    [GeneratedRegex(@"(\[[0-9]{1,3}\])")]
    private static partial Regex Marker();
}
