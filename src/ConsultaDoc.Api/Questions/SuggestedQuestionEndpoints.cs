using ConsultaDoc.Application.Questions;
using ConsultaDoc.Domain;

namespace ConsultaDoc.Api.Questions;

public sealed record SuggestedQuestionRequest(string? Texto);

/// <summary>O contrato JSON de uma pergunta sugerida. O front tem a mesma forma em <c>SuggestedQuestionItem</c>.</summary>
public sealed record SuggestedQuestionResponse(Guid Id, string Texto)
{
    public static SuggestedQuestionResponse From(SuggestedQuestion question) => new(question.Id, question.Text);
}

public static class SuggestedQuestionEndpoints
{
    public static void MapSuggestedQuestions(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/suggested-questions");

        group.MapGet("", async (ISuggestedQuestionRepository questions, CancellationToken ct) =>
            (await questions.ListAsync(ct)).Select(SuggestedQuestionResponse.From));

        group.MapPost("", async (
            SuggestedQuestionRequest request, ISuggestedQuestionRepository questions, TimeProvider time, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Texto))
                return Results.Problem("Escreva uma pergunta.", statusCode: StatusCodes.Status400BadRequest);

            var question = new SuggestedQuestion(request.Texto.Trim(), time.GetUtcNow());
            await questions.AddAsync(question, ct);
            return Results.Created((string?)null, SuggestedQuestionResponse.From(question));
        }).RequireAuthorization();

        group.MapDelete("{id:guid}", async (Guid id, ISuggestedQuestionRepository questions, CancellationToken ct) =>
        {
            await questions.RemoveAsync(id, ct);
            return Results.NoContent();
        }).RequireAuthorization();
    }
}
