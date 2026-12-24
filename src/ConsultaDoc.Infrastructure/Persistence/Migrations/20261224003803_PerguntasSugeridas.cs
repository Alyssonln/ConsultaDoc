using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ConsultaDoc.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PerguntasSugeridas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SuggestedQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SuggestedQuestions", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "SuggestedQuestions",
                columns: new[] { "Id", "Text" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-7000-8000-000000000001"), "Como implementar RAG em .NET?" },
                    { new Guid("00000000-0000-7000-8000-000000000002"), "O que é a interface IChatClient e para que ela serve?" },
                    { new Guid("00000000-0000-7000-8000-000000000003"), "O que é HNSW e por que ele é usado na busca vetorial?" },
                    { new Guid("00000000-0000-7000-8000-000000000004"), "Qual estratégia de busca é recomendada para RAG: busca híbrida, HyDE ou reescrita de consulta?" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SuggestedQuestions");
        }
    }
}
