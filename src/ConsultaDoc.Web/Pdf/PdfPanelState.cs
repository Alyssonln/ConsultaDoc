using ConsultaDoc.Web.Documents;
using ConsultaDoc.Web.Questions;

namespace ConsultaDoc.Web.Pdf;

/// <summary>O que o painel mostra. Vindo de uma citação, traz o número dela e o trecho a destacar.</summary>
public sealed record PdfView(Guid DocumentId, string Title, int Page, int? CitationNumber = null, string? Highlight = null);

/// <summary>O PDF aberto, se houver um: por uma citação da resposta ou pela gaveta. Uma pergunta nova fecha o painel.</summary>
public sealed class PdfPanelState : IDisposable
{
    private readonly QuestionState _questions;

    public PdfPanelState(QuestionState questions)
    {
        _questions = questions;
        _questions.Changed += CloseOnNewQuestion;
    }

    /// <summary><c>null</c> com o painel fechado.</summary>
    public PdfView? Current { get; private set; }

    public event Action? Changed;

    public void OpenDocument(DocumentItem document) => Show(new PdfView(document.Id, document.Titulo, Page: 1));

    /// <summary>Abre a página de uma citação da resposta atual, pelo número dela.</summary>
    public void OpenCitation(int number)
    {
        if (_questions.Answer?.Citacoes.FirstOrDefault(c => c.Numero == number) is { } citation)
            Show(new PdfView(citation.DocumentoId, citation.TituloDocumento, citation.Pagina, number, citation.TextoTrecho));
    }

    public void Close() => Show(null);

    private void Show(PdfView? view)
    {
        Current = view;
        Changed?.Invoke();
    }

    private void CloseOnNewQuestion()
    {
        if (_questions.Phase == QuestionPhase.Searching && Current is not null)
            Close();
    }

    public void Dispose() => _questions.Changed -= CloseOnNewQuestion;
}
