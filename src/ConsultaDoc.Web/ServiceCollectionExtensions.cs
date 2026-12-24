using ConsultaDoc.Web.Documents;
using ConsultaDoc.Web.Pdf;
using ConsultaDoc.Web.Questions;
using ConsultaDoc.Web.Security;
using Microsoft.Extensions.DependencyInjection;

namespace ConsultaDoc.Web;

public static class ServiceCollectionExtensions
{
    /// <summary>O estado da página. Precisa de um <see cref="HttpClient"/> da API e de um <see cref="TimeProvider"/>.</summary>
    public static IServiceCollection AddConsultaDocState(this IServiceCollection services) => services
        .AddScoped<DocumentsApi>()
        .AddScoped<DocumentsState>()
        .AddScoped<QuestionsApi>()
        .AddScoped<ScopeSelection>()
        .AddScoped<QuestionState>()
        .AddScoped<SuggestedQuestions>()
        .AddScoped<PdfPanelState>()
        .AddScoped<AdminSession>()
        .AddScoped<AdminApi>();
}
