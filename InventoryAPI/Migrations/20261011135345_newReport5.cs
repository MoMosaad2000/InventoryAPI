using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class newReport5 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Create the replacement index first. Its leading SalesmanId column
            // supports the existing SalesDailyReports -> Salesmen foreign key.
            migrationBuilder.CreateIndex(
                name: "IX_SalesDailyReports_SalesmanId_ReportDate",
                table: "SalesDailyReports",
                columns: new[] { "SalesmanId", "ReportDate" },
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_SalesDailyReports_SalesmanId",
                table: "SalesDailyReports");

            migrationBuilder.AlterColumn<string>(
                name: "RepresentativeName",
                table: "SalesDailyReports",
                type: "varchar(250)",
                maxLength: 250,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(150)",
                oldMaxLength: 150)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep an index supporting the foreign key throughout rollback.
            migrationBuilder.CreateIndex(
                name: "IX_SalesDailyReports_SalesmanId",
                table: "SalesDailyReports",
                column: "SalesmanId");

            migrationBuilder.DropIndex(
                name: "IX_SalesDailyReports_SalesmanId_ReportDate",
                table: "SalesDailyReports");

            migrationBuilder.AlterColumn<string>(
                name: "RepresentativeName",
                table: "SalesDailyReports",
                type: "varchar(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(250)",
                oldMaxLength: 250)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
