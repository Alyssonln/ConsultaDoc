using ConsultaDoc.Application.Ingestion;
using ConsultaDoc.Domain;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;
using Pgvector;

namespace ConsultaDoc.Infrastructure.Persistence;

public sealed class ConsultaDocDbContext(DbContextOptions<ConsultaDocDbContext> options) : DbContext(options)
{
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<Collection> Collections => Set<Collection>();
    public DbSet<Chunk> Chunks => Set<Chunk>();
    public DbSet<SuggestedQuestion> SuggestedQuestions => Set<SuggestedQuestion>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasPostgresExtension("vector");
        model.HasPostgresExtension("unaccent");

        model.Entity<Collection>().Property(c => c.Id).ValueGeneratedNever();

        model.Entity<Document>(document =>
        {
            document.Property(d => d.Id).ValueGeneratedNever();
            document.Property(d => d.Status).HasConversion<string>();
            document.HasIndex(d => d.Sha256).IsUnique();
            document.HasOne<Collection>().WithMany().HasForeignKey(d => d.CollectionId).OnDelete(DeleteBehavior.SetNull);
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

            // A configuração pt_unaccent é criada na migração BuscaHibrida.
            chunk.Property<NpgsqlTsVector>("SearchVector")
                .HasComputedColumnSql("""to_tsvector('pt_unaccent', "NormalizedText")""", stored: true)
                .IsRequired();
            chunk.HasIndex("SearchVector").HasMethod("gin");
        });

        model.Entity<SuggestedQuestion>(question =>
        {
            question.Property(q => q.Id).ValueGeneratedNever();

            // A lista inicial, para o tema da demo. Os ids fixos vêm antes de qualquer UUID v7 novo.
            question.HasData(
                Initial(1, "Como implementar RAG em .NET?"),
                Initial(2, "O que é a interface IChatClient e para que ela serve?"),
                Initial(3, "O que é HNSW e por que ele é usado na busca vetorial?"),
                Initial(4, "Qual estratégia de busca é recomendada para RAG: busca híbrida, HyDE ou reescrita de consulta?"));

            static object Initial(int order, string text) => new { Id = new Guid($"00000000-0000-7000-8000-{order:D12}"), Text = text };
        });
    }
}
