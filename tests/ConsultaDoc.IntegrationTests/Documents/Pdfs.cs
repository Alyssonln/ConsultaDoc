using System.Text;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace ConsultaDoc.IntegrationTests.Documents;

/// <summary>PDFs pequenos gerados na hora. Textos diferentes dão arquivos diferentes, então não colidem como duplicata.</summary>
internal static class Pdfs
{
    /// <summary>Um PDF com uma página por item; cada item é a lista de linhas da página.</summary>
    public static byte[] ComPaginas(params string[][] paginas)
    {
        using var builder = new PdfDocumentBuilder();
        var fonte = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var linhas in paginas)
        {
            var pagina = builder.AddPage(PageSize.A4);
            var y = 780;
            foreach (var linha in linhas)
            {
                pagina.AddText(linha, 11, new PdfPoint(50, y), fonte);
                y -= 14;
            }
        }
        return builder.Build();
    }

    /// <summary>As linhas das colunas são gravadas intercaladas, como fazem muitos geradores de PDF.</summary>
    public static byte[] ComDuasColunas(string[] esquerda, string[] direita)
    {
        using var builder = new PdfDocumentBuilder();
        var fonte = builder.AddStandard14Font(Standard14Font.Helvetica);
        var pagina = builder.AddPage(PageSize.A4);
        for (var i = 0; i < esquerda.Length; i++)
        {
            pagina.AddText(esquerda[i], 11, new PdfPoint(50, 780 - 14 * i), fonte);
            pagina.AddText(direita[i], 11, new PdfPoint(320, 780 - 14 * i), fonte);
        }
        return builder.Build();
    }

    /// <summary>Páginas só com o número, sem texto suficiente para um trecho.</summary>
    public static byte[] ComPaginasVazias(int quantidade) =>
        ComPaginas([.. Enumerable.Range(1, quantidade).Select(n => new[] { $"{n}" })]);

    /// <summary>
    /// PDF cifrado (RC4 de 40 bits) cuja senha de abertura não é vazia: os hashes /O e /U são arbitrários,
    /// então nenhuma senha conferida pelo leitor bate.
    /// </summary>
    public static byte[] ComSenha()
    {
        var hash = string.Concat(Enumerable.Repeat("5A", 32));
        string[] objetos =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] >>",
            $"<< /Filter /Standard /V 1 /R 2 /Length 40 /P -4 /O <{hash}> /U <{hash}> >>",
        ];
        var pdf = new StringBuilder("%PDF-1.4\n");
        var posicoes = new List<int>();
        for (var i = 0; i < objetos.Length; i++)
        {
            posicoes.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objetos[i]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objetos.Length + 1}\n0000000000 65535 f \n");
        foreach (var posicao in posicoes)
            pdf.Append($"{posicao:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objetos.Length + 1} /Root 1 0 R /Encrypt 4 0 R /ID [<{hash[..32]}> <{hash[..32]}>] >>\n");
        pdf.Append($"startxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }
}
