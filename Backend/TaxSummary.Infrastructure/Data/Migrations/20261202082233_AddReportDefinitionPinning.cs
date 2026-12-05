using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaxSummary.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReportDefinitionPinning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPinned",
                table: "ReportDefinitions",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "PinnedAt",
                table: "ReportDefinitions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportDefinitions_IsPinned_PinnedAt",
                table: "ReportDefinitions",
                columns: new[] { "IsPinned", "PinnedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ReportDefinitions_IsPinned_PinnedAt",
                table: "ReportDefinitions");

            migrationBuilder.DropColumn(
                name: "IsPinned",
                table: "ReportDefinitions");

            migrationBuilder.DropColumn(
                name: "PinnedAt",
                table: "ReportDefinitions");
        }
    }
}
