using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaxSummary.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReportFreshnessTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReportFreshnessPolicyJson",
                table: "SystemSettings",
                type: "TEXT",
                maxLength: 2000,
                nullable: false,
                defaultValue: "{\"enabled\":true,\"excelDefaultIntervalDays\":14,\"sqlServerDefaultIntervalDays\":30,\"systemDefaultIntervalDays\":30,\"warningLeadDays\":3,\"ttlWarningLeadDays\":5}");

            migrationBuilder.AddColumn<DateTime>(
                name: "FreshnessSnoozedUntil",
                table: "ReportDefinitions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastDataRefreshedAt",
                table: "ReportDefinitions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RefreshIntervalDays",
                table: "ReportDefinitions",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReportFreshnessPolicyJson",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "FreshnessSnoozedUntil",
                table: "ReportDefinitions");

            migrationBuilder.DropColumn(
                name: "LastDataRefreshedAt",
                table: "ReportDefinitions");

            migrationBuilder.DropColumn(
                name: "RefreshIntervalDays",
                table: "ReportDefinitions");
        }
    }
}
