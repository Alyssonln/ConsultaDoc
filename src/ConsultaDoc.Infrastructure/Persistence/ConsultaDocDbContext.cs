using ConsultaDoc.Application.Ingestion;
using ConsultaDoc.Domain;
using Microsoft.EntityFrameworkCore;
using Pgvector;

namespace ConsultaDoc.Infrastructure.Persistence;

public sealed class ConsultaDocDbContext(DbContextOptions<ConsultaDocDbContext> options) : DbContext(options)
{
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<Chunk> Chunks => Set<Chunk>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasPostgresExtension("vector");

        model.Entity<Document>(document =>
        {
            document.Property(d => d.Id).ValueGeneratedNever();
            document.Property(d => d.Status).HasConversion<string>();
            document.HasIndex(d => d.Sha256).IsUnique();
        });

        model.Entity<Chunk>(chunk =>
        {
            chunk.Property(c => c.Id).ValueGeneratedNever();
            chunk.HasOne<Document>().WithMany().HasForeignKey(c => c.DocumentId).OnDelete(DeleteBehavior.Cascade);
            chunk.HasIndex(c => new { c.DocumentId, c.Page, c.Order }).IsUnique();

            chunk.Property(c => c.Embedding)
                .HasConversion(floats => new Vector(floats), vector => vector.ToArray())
                .HasColumnType($"vector({EmbeddingOptions.DimensoesDoBanco})");
            chunk.HasIndex(c => c.Embedding).HasMethod("hnsw").HasOperators("vector_cosine_ops");
        });
    }
}
