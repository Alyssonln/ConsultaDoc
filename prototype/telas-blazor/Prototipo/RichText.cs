// PROTÓTIPO — Markdown limitado (parágrafos, listas, negrito) + marcadores [n], sem HTML cru.
using System.Text.RegularExpressions;

namespace ConsultaDoc.Web.Prototipo.Prototipo;

public enum SegKind { Text, Bold, Cite }
public record Segment(SegKind Kind, string Value);
public record Block(bool IsList, List<List<Segment>> Lines);

public static class RichText
{
    static readonly Regex Inline = new(@"(\*\*.+?\*\*|\[\d+\])");

    public static List<Block> Parse(string text)
    {
        var blocks = new List<Block>();
        foreach (var chunk in text.Split("\n\n"))
        {
            var lines = chunk.Split('\n').Where(l => l.Length > 0).ToList();
            var para = lines.Where(l => !l.StartsWith("- ")).ToList();
            var items = lines.Where(l => l.StartsWith("- ")).Select(l => l[2..]).ToList();
            if (para.Count > 0) blocks.Add(new(false, [Segments(string.Join(" ", para))]));
            if (items.Count > 0) blocks.Add(new(true, items.Select(Segments).ToList()));
        }
        return blocks;
    }

    static List<Segment> Segments(string s) =>
        Inline.Split(s).Where(p => p.Length > 0).Select(p =>
            p.StartsWith("**") && p.EndsWith("**") && p.Length > 4 ? new Segment(SegKind.Bold, p[2..^2])
            : Regex.IsMatch(p, @"^\[\d+\]$") ? new Segment(SegKind.Cite, p[1..^1])
            : new Segment(SegKind.Text, p)).ToList();
}
