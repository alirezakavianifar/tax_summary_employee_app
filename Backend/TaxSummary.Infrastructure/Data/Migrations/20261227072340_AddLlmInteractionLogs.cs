using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaxSummary.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLlmInteractionLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CurrentWorkflowStepKey",
                table: "PayrollDepartmentEntries",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CurrentWorkflowStepOrder",
                table: "PayrollDepartmentEntries",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LlmInteractionLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Username = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Role = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    FeatureKey = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    InputHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    PromptSummary = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CachedResponse = table.Column<string>(type: "TEXT", nullable: true),
                    DurationMs = table.Column<long>(type: "INTEGER", nullable: false),
                    Succeeded = table.Column<bool>(type: "INTEGER", nullable: false),
                    ErrorCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmInteractionLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PayrollCycleTableConfigs",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    ConfigJson = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollCycleTableConfigs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PayrollDepartmentApprovalActions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PayrollDepartmentEntryId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ActionType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    FromStepKey = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    ToStepKey = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    PerformedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    PerformedByRole = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollDepartmentApprovalActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PayrollDepartmentApprovalActions_PayrollDepartmentEntries_PayrollDepartmentEntryId",
                        column: x => x.PayrollDepartmentEntryId,
                        principalTable: "PayrollDepartmentEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PayrollValidationRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MaxOvertimeHoursStandard = table.Column<double>(type: "REAL", nullable: false),
                    MaxOvertimeHoursLabor = table.Column<double>(type: "REAL", nullable: false),
                    EnableMinOvertimeThreshold = table.Column<bool>(type: "INTEGER", nullable: false),
                    MinOvertimeHoursThreshold = table.Column<double>(type: "REAL", nullable: false),
                    RequireIntegerOvertime = table.Column<bool>(type: "INTEGER", nullable: false),
                    MaxWelfarePercentage = table.Column<double>(type: "REAL", nullable: false),
                    EnableMinWelfareThreshold = table.Column<bool>(type: "INTEGER", nullable: false),
                    MinWelfarePercentageThreshold = table.Column<double>(type: "REAL", nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollValidationRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PayrollWorkflowSteps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StepKey = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    StepOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsMandatory = table.Column<bool>(type: "INTEGER", nullable: false),
                    AllowedRoles = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollWorkflowSteps", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TaxSqlStatementSources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 250, nullable: false),
                    ConnectionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    QueryMode = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    SchemaName = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    ObjectName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    CustomSqlQuery = table.Column<string>(type: "TEXT", nullable: true),
                    ColumnMappingJson = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxSqlStatementSources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaxSqlStatementSources_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TaxStatementDossiers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    TaxpayerName = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    NationalId = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    EconomicCode = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    TaxSource = table.Column<string>(type: "TEXT", maxLength: 250, nullable: true),
                    TaxOffice = table.Column<string>(type: "TEXT", maxLength: 250, nullable: true),
                    YearsSpan = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    SourceType = table.Column<int>(type: "INTEGER", nullable: false),
                    SourceFileName = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    SqlConnectionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SqlSourceConfigJson = table.Column<string>(type: "TEXT", nullable: true),
                    TotalRowCount = table.Column<int>(type: "INTEGER", nullable: false),
                    TotalDebit = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    TotalCredit = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    NetBalance = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    CalculatedPenaltyTotal = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxStatementDossiers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaxStatementDossiers_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TaxStatementEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    DossierId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RowOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    DebtType = table.Column<string>(type: "TEXT", maxLength: 400, nullable: false),
                    TxnType = table.Column<string>(type: "TEXT", maxLength: 250, nullable: false),
                    TaxYear = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Period = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    Entity = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    TxnId = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    ValueDate = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    ApplyDate = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    SettleMark = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    SettleDate = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Direction = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Debit = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Credit = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxStatementEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaxStatementEntries_TaxStatementDossiers_DossierId",
                        column: x => x.DossierId,
                        principalTable: "TaxStatementDossiers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LlmInteractionLogs_CreatedAt",
                table: "LlmInteractionLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_LlmInteractionLogs_FeatureKey_InputHash",
                table: "LlmInteractionLogs",
                columns: new[] { "FeatureKey", "InputHash" });

            migrationBuilder.CreateIndex(
                name: "IX_PayrollDepartmentApprovalActions_EntryId",
                table: "PayrollDepartmentApprovalActions",
                column: "PayrollDepartmentEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollWorkflowSteps_StepKey",
                table: "PayrollWorkflowSteps",
                column: "StepKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayrollWorkflowSteps_StepOrder",
                table: "PayrollWorkflowSteps",
                column: "StepOrder");

            migrationBuilder.CreateIndex(
                name: "IX_TaxSqlStatementSources_ConnectionId",
                table: "TaxSqlStatementSources",
                column: "ConnectionId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxSqlStatementSources_CreatedAt",
                table: "TaxSqlStatementSources",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TaxSqlStatementSources_CreatedByUserId",
                table: "TaxSqlStatementSources",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxStatementDossiers_CreatedAt",
                table: "TaxStatementDossiers",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TaxStatementDossiers_CreatedByUserId",
                table: "TaxStatementDossiers",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxStatementDossiers_NationalId",
                table: "TaxStatementDossiers",
                column: "NationalId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxStatementEntries_DossierId_RowOrder",
                table: "TaxStatementEntries",
                columns: new[] { "DossierId", "RowOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LlmInteractionLogs");

            migrationBuilder.DropTable(
                name: "PayrollCycleTableConfigs");

            migrationBuilder.DropTable(
                name: "PayrollDepartmentApprovalActions");

            migrationBuilder.DropTable(
                name: "PayrollValidationRules");

            migrationBuilder.DropTable(
                name: "PayrollWorkflowSteps");

            migrationBuilder.DropTable(
                name: "TaxSqlStatementSources");

            migrationBuilder.DropTable(
                name: "TaxStatementEntries");

            migrationBuilder.DropTable(
                name: "TaxStatementDossiers");

            migrationBuilder.DropColumn(
                name: "CurrentWorkflowStepKey",
                table: "PayrollDepartmentEntries");

            migrationBuilder.DropColumn(
                name: "CurrentWorkflowStepOrder",
                table: "PayrollDepartmentEntries");
        }
    }
}
