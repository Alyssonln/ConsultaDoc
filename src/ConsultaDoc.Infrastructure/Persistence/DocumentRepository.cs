using ConsultaDoc.Application.Documents;
using ConsultaDoc.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ConsultaDoc.Infrastructure.Persistence;

internal sealed class DocumentRepository(ConsultaDocDbContext db) : IDocumentRepository
{
    public async Task<IReadOnlyList<Document>> ListAsync(CancellationToken ct) =>
        await db.Documents.AsNoTracking().OrderByDescending(d => d.CreatedAt).ThenByDescending(d => d.Id).ToListAsync(ct);

    public Task<Document?> FindAsync(Guid id, CancellationToken ct) =>
        db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, ct);

    public Task<Document?> FindByHashAsync(string sha256, CancellationToken ct) =>
        db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Sha256 == sha256, ct);

    public async Task<bool> TryAddAsync(Document document, CancellationToken ct)
    {
        db.Documents.Add(document);
        try
        {
            await SaveAndDetachAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    public async Task<bool> MoveToCollectionAsync(Guid id, Guid? collectionId, CancellationToken ct)
    {
        try
        {
            return await db.Documents.Where(d => d.Id == id)
                .ExecuteUpdateAsync(set => set.SetProperty(d => d.CollectionId, collectionId), ct) > 0;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return false;
        }
    }

    public Task SaveAsync(Document document, IReadOnlyList<Chunk> newChunks, CancellationToken ct)
    {
        db.Documents.Update(document).Property(d => d.CollectionId).IsModified = false;
        db.Chunks.AddRange(newChunks);
        return SaveAndDetachAsync(ct);
    }

    // Sem isso, uma gravação que falhou seria repetida pela gravação seguinte.
    private async Task SaveAndDetachAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }
}
