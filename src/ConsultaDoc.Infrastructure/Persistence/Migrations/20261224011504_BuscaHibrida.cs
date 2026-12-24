using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace ConsultaDoc.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BuscaHibrida : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,")
                .Annotation("Npgsql:PostgresExtension:vector", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");

            // Cópia de "portuguese" sem diferenciar acentos. As palavras vazias saem antes do unaccent, que as esconderia
            // do dicionário português ("não" viraria "nao", que não está na lista dele).
            migrationBuilder.Sql("""
                CREATE TEXT SEARCH DICTIONARY pt_stop (TEMPLATE = pg_catalog.simple, STOPWORDS = portuguese, ACCEPT = false);
                CREATE TEXT SEARCH CONFIGURATION pt_unaccent (COPY = pg_catalog.portuguese);
                ALTER TEXT SEARCH CONFIGURATION pt_unaccent
                    ALTER MAPPING FOR asciiword, asciihword, hword_asciipart, word, hword, hword_part
                    WITH pt_stop, unaccent, portuguese_stem;
                """);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedText",
                table: "Chunks",
                type: "text",
                nullable: false,
                defaultValue: "");

            // Os trechos que já existem: as regras do TermNormalizer nesta data. O texto deles já passou por NFKC.
            migrationBuilder.Sql("""
                UPDATE "Chunks" SET "NormalizedText" = lower(
                    regexp_replace(regexp_replace(regexp_replace(regexp_replace(replace("Text", '/', ' '),
                        '\y[nN]\.?[oO°]\.?\s*(?=[0-9])', '', 'g'),
                        '\yarts?(?:\.\s*|\s+(?=[0-9]))', 'artigo ', 'gi'),
                        '\y(?:([[:alpha:]]{2,5})[-\u2010-\u2013\u2212]\s?|(?!(?:DE|D[AO]S?|EM|N[AO]S?|AOS?|ATÉ|POR|COM|SEM|QUE|OU|LEI|ITEM|ANEXO|PARTE|NOTA|ANO|MÊS)\s)([[:upper:]]{2,5}|[b-df-hj-np-tv-zB-DF-HJ-NP-TV-Z]{2,5})\s(?:[-\u2010-\u2013\u2212]\s)?)([0-9]+)', '\1\2\3', 'g'),
                        '\y([0-9]+)[oa]\y', '\1', 'gi'));
                """);

            migrationBuilder.AddColumn<NpgsqlTsVector>(
                name: "SearchVector",
                table: "Chunks",
                type: "tsvector",
                nullable: false,
                computedColumnSql: "to_tsvector('pt_unaccent', \"NormalizedText\")",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chunks_SearchVector",
                table: "Chunks",
                column: "SearchVector")
                .Annotation("Npgsql:IndexMethod", "gin");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Chunks_SearchVector",
                table: "Chunks");

            migrationBuilder.DropColumn(
                name: "SearchVector",
                table: "Chunks");

            migrationBuilder.DropColumn(
                name: "NormalizedText",
                table: "Chunks");

            migrationBuilder.Sql("""
                DROP TEXT SEARCH CONFIGURATION pt_unaccent;
                DROP TEXT SEARCH DICTIONARY pt_stop;
                """);

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:vector", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");
        }
    }
}
