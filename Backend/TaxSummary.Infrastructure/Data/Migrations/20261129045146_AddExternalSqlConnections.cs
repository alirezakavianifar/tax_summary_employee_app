using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaxSummary.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddExternalSqlConnections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                CREATE TABLE IF NOT EXISTS ""ExternalSqlConnections"" (
                    ""Id"" TEXT NOT NULL CONSTRAINT ""PK_ExternalSqlConnections"" PRIMARY KEY,
                    ""Name"" TEXT NOT NULL,
                    ""ServerAddress"" TEXT NOT NULL,
                    ""Port"" INTEGER NULL,
                    ""DatabaseName"" TEXT NOT NULL,
                    ""AuthType"" TEXT NOT NULL DEFAULT 'SqlAuth',
                    ""Username"" TEXT NULL,
                    ""EncryptedPassword"" TEXT NULL,
                    ""EncryptConnection"" INTEGER NOT NULL DEFAULT 1,
                    ""TrustServerCertificate"" INTEGER NOT NULL DEFAULT 1,
                    ""ConnectionTimeoutSeconds"" INTEGER NOT NULL DEFAULT 15,
                    ""IsActive"" INTEGER NOT NULL DEFAULT 1,
                    ""LastTestedAt"" TEXT NULL,
                    ""LastTestSuccess"" INTEGER NULL,
                    ""CreatedByUserId"" TEXT NULL,
                    ""CreatedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NULL,
                    CONSTRAINT ""FK_ExternalSqlConnections_Users_CreatedByUserId"" FOREIGN KEY (""CreatedByUserId"") REFERENCES ""Users"" (""Id"") ON DELETE SET NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ExternalSqlConnections_Name"" ON ""ExternalSqlConnections"" (""Name"");
                CREATE INDEX IF NOT EXISTS ""IX_ExternalSqlConnections_CreatedByUserId"" ON ""ExternalSqlConnections"" (""CreatedByUserId"");
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExternalSqlConnections");
        }
    }
}
