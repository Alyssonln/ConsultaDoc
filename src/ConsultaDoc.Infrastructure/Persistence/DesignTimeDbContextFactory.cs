using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ConsultaDoc.Infrastructure.Persistence;

/// <summary>Só para o <c>dotnet ef</c>: gera migrações sem subir a API nem precisar de um banco.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ConsultaDocDbContext>
{
    public ConsultaDocDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ConsultaDocDbContext>()
            .UseNpgsql("Host=localhost;Database=consultadoc", npgsql => npgsql.UseVector())
            .Options);
}
