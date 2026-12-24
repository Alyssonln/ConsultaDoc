using ConsultaDoc.Application.Questions;
using ConsultaDoc.Domain;
using Microsoft.EntityFrameworkCore;

namespace ConsultaDoc.Infrastructure.Persistence;

internal sealed class SuggestedQuestionRepository(ConsultaDocDbContext db) : ISuggestedQuestionRepository
{
    public async Task<IReadOnlyList<SuggestedQuestion>> ListAsync(CancellationToken ct) =>
        await db.SuggestedQuestions.AsNoTracking().OrderBy(q => q.Id).ToListAsync(ct);

    public Task AddAsync(SuggestedQuestion question, CancellationToken ct)
    {
        db.SuggestedQuestions.Add(question);
        return db.SaveChangesAsync(ct);
    }

    public Task RemoveAsync(Guid id, CancellationToken ct) =>
        db.SuggestedQuestions.Where(q => q.Id == id).ExecuteDeleteAsync(ct);
}
