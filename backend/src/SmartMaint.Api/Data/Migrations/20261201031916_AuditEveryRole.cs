using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartMaint.Api.Data.Migrations
{
    /// <summary>
    /// Meeting note 01/12 (decision 20): the audit log records the actions of every role. account_id (FK accounts) is the
    /// actor; admin_id (the ERD column) becomes optional and is only set for an Administrator. Additive: the code deployed
    /// before keeps writing admin_id, and those rows are read as that Administrator's.
    /// </summary>
    public partial class AuditEveryRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<long>(
                name: "admin_id",
                table: "audit_logs",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<long>(
                name: "account_id",
                table: "audit_logs",
                type: "bigint",
                nullable: true);

            // Every row so far was an Administrator's: the actor is that account.
            migrationBuilder.Sql("UPDATE audit_logs SET account_id = admin_id WHERE account_id IS NULL;");

            migrationBuilder.InsertData(
                table: "audit_log_target_operations",
                columns: new[] { "id", "name" },
                values: new object[] { 12L, "action" });

            migrationBuilder.InsertData(
                table: "audit_log_target_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 12L, "case" },
                    { 13L, "maintenance_plan" },
                    { 14L, "asset_change_list" },
                    { 15L, "checklist" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_account_id",
                table: "audit_logs",
                column: "account_id");

            migrationBuilder.AddForeignKey(
                name: "fk_audit_logs_accounts_account_id",
                table: "audit_logs",
                column: "account_id",
                principalTable: "accounts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_audit_logs_accounts_account_id",
                table: "audit_logs");

            migrationBuilder.DropIndex(
                name: "ix_audit_logs_account_id",
                table: "audit_logs");

            migrationBuilder.DeleteData(
                table: "audit_log_target_operations",
                keyColumn: "id",
                keyValue: 12L);

            migrationBuilder.DeleteData(
                table: "audit_log_target_types",
                keyColumn: "id",
                keyValue: 12L);

            migrationBuilder.DeleteData(
                table: "audit_log_target_types",
                keyColumn: "id",
                keyValue: 13L);

            migrationBuilder.DeleteData(
                table: "audit_log_target_types",
                keyColumn: "id",
                keyValue: 14L);

            migrationBuilder.DeleteData(
                table: "audit_log_target_types",
                keyColumn: "id",
                keyValue: 15L);

            migrationBuilder.DropColumn(
                name: "account_id",
                table: "audit_logs");

            migrationBuilder.AlterColumn<long>(
                name: "admin_id",
                table: "audit_logs",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);
        }
    }
}
