using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaxSummary.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLlmEmbeddingMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClauseLabel",
                table: "LlmEmbeddingEntries",
                type: "TEXT",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TextExcerpt",
                table: "LlmEmbeddingEntries",
                type: "TEXT",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "LlmEmbeddingEntries",
                type: "TEXT",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClauseLabel",
                table: "LlmEmbeddingEntries");

            migrationBuilder.DropColumn(
                name: "TextExcerpt",
                table: "LlmEmbeddingEntries");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "LlmEmbeddingEntries");
        }
    }
}
