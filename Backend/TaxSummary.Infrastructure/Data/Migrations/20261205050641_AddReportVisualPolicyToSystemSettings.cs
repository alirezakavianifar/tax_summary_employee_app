using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaxSummary.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReportVisualPolicyToSystemSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReportVisualPolicyJson",
                table: "SystemSettings",
                type: "TEXT",
                maxLength: 8000,
                nullable: false,
                defaultValue: "{\"motionMode\":\"full\",\"respectReducedMotion\":true,\"allowCreatorCustomization\":false,\"allowPresetCustomization\":false,\"allowedThemes\":[\"blue\",\"emerald\",\"purple\",\"amber\",\"rose\",\"cyan\",\"indigo\",\"slate\"],\"allowedEffects\":[\"none\",\"subtle-lift\",\"shimmer\",\"glow\",\"pulse-ring\"],\"enableTableDataBars\":true,\"enableSemanticBadges\":true,\"enableSkeletonLoading\":true,\"enableLiveBeacons\":true,\"enableEntranceAnimation\":true,\"systemDefault\":{\"colorTheme\":\"amber\",\"cardStyle\":\"classic\",\"hoverEffect\":\"subtle-lift\",\"tableDensity\":\"normal\",\"showDataBars\":true,\"semanticBadges\":true,\"rowHighlightMode\":\"zebra\"},\"excelDefault\":{\"colorTheme\":\"emerald\",\"cardStyle\":\"classic\",\"hoverEffect\":\"subtle-lift\",\"tableDensity\":\"normal\",\"showDataBars\":true,\"semanticBadges\":true,\"rowHighlightMode\":\"zebra\"},\"sqlServerDefault\":{\"colorTheme\":\"blue\",\"cardStyle\":\"classic\",\"hoverEffect\":\"subtle-lift\",\"showLiveBeacon\":true,\"tableDensity\":\"normal\",\"showDataBars\":true,\"semanticBadges\":true,\"rowHighlightMode\":\"zebra\"},\"presetDefault\":{\"colorTheme\":\"amber\",\"cardStyle\":\"classic\",\"hoverEffect\":\"subtle-lift\",\"tableDensity\":\"normal\",\"showDataBars\":true,\"semanticBadges\":true,\"rowHighlightMode\":\"zebra\"}}");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReportVisualPolicyJson",
                table: "SystemSettings");
        }
    }
}
