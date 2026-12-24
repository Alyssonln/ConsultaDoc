using ConsultaDoc.Application.Ingestion;

namespace ConsultaDoc.Application.Documents;

public interface IPdfReader
{
    /// <summary>Abre o PDF sem extrair o texto. O stream precisa de busca (seek) e continua aberto.</summary>
    PdfInspection Inspect(Stream pdf);

    /// <summary>
    /// O texto já limpo de cada página, em ordem de leitura. Lê uma página por vez, para o PDF não ocupar a memória toda.
    /// </summary>
    IEnumerable<PageText> ReadPages(Stream pdf);
}

public enum PdfCondition { Readable, NotPdf, PasswordProtected }

public sealed record PdfInspection(PdfCondition Condition, int PageCount = 0);
