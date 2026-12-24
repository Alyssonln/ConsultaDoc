using System.Buffers;
using ConsultaDoc.Application.Documents;
using ConsultaDoc.Application.Ingestion;
using Microsoft.Extensions.Logging;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;
using UglyToad.PdfPig.DocumentLayoutAnalysis.ReadingOrderDetector;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;
using UglyToad.PdfPig.Exceptions;

namespace ConsultaDoc.Infrastructure.Pdf;

internal sealed partial class PdfPigReader(ILogger<PdfPigReader> logger) : IPdfReader
{
    private const int HeaderSearchLength = 1024;

    public PdfInspection Inspect(Stream pdf)
    {
        if (!HasPdfHeader(pdf))
            return new PdfInspection(PdfCondition.NotPdf);

        try
        {
            using var document = PdfDocument.Open(pdf);
            return document.NumberOfPages > 0
                ? new PdfInspection(PdfCondition.Readable, document.NumberOfPages)
                : new PdfInspection(PdfCondition.NotPdf);
        }
        catch (PdfDocumentEncryptedException)
        {
            return new PdfInspection(PdfCondition.PasswordProtected);
        }
        catch (Exception ex)
        {
            // Num PDF corrompido, o PdfPig lança tipos variados além de PdfDocumentFormatException.
            LogUnreadable(ex);
            return new PdfInspection(PdfCondition.NotPdf);
        }
    }

    public IEnumerable<PageText> ReadPages(Stream pdf)
    {
        using var document = PdfDocument.Open(pdf);
        for (var number = 1; number <= document.NumberOfPages; number++)
            yield return new PageText(number, PageTextCleaner.Clean(ExtractText(document.GetPage(number))));
    }

    // Modo de layout: agrupa as letras em blocos e os ordena, o que resolve páginas de duas colunas.
    private static string ExtractText(Page page)
    {
        var words = NearestNeighbourWordExtractor.Instance.GetWords(page.Letters).ToList();
        if (words.Count == 0)
            return "";

        var blocks = UnsupervisedReadingOrderDetector.Instance.Get(DocstrumBoundingBoxes.Instance.GetBlocks(words));
        return string.Join("\n\n", blocks.Select(block => string.Join('\n', block.TextLines.Select(line => line.Text))));
    }

    // A especificação pede o cabeçalho no início, mas os leitores aceitam até 1024 bytes de lixo antes dele.
    private static bool HasPdfHeader(Stream pdf)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(HeaderSearchLength);
        try
        {
            pdf.Position = 0;
            var read = pdf.ReadAtLeast(buffer.AsSpan(0, HeaderSearchLength), HeaderSearchLength, throwOnEndOfStream: false);
            pdf.Position = 0;
            return buffer.AsSpan(0, read).IndexOf("%PDF-"u8) >= 0;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    [LoggerMessage(LogLevel.Information, "Upload recusado: o PdfPig não abriu o arquivo.")]
    private partial void LogUnreadable(Exception exception);
}
