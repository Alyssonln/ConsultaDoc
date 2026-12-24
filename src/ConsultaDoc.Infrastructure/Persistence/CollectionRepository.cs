using ConsultaDoc.Application.Documents;
using ConsultaDoc.Domain;
using Microsoft.EntityFrameworkCore;

namespace ConsultaDoc.Infrastructure.Persistence;

internal sealed class CollectionRepository(ConsultaDocDbContext db) : ICollectionRepository
{
    public async Task<IReadOnlyList<Collection>> ListAsync(CancellationToken ct) =>
        await db.Collections.AsNoTracking().OrderBy(c => c.Name).ThenBy(c => c.Id).ToListAsync(ct);

    public Task AddAsync(Collection collection, CancellationToken ct)
    {
        db.Collections.Add(collection);
        return db.SaveChangesAsync(ct);
    }

    public async Task<bool> RenameAsync(Guid id, string name, CancellationToken ct) =>
        await db.Collections.Where(c => c.Id == id).ExecuteUpdateAsync(set => set.SetProperty(c => c.Name, name), ct) > 0;

    // A chave estrangeira do documento (ON DELETE SET NULL) o deixa sem coleção.
    public Task RemoveAsync(Guid id, CancellationToken ct) =>
        db.Collections.Where(c => c.Id == id).ExecuteDeleteAsync(ct);
}
