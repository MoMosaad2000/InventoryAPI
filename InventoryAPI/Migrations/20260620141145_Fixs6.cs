using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class Fixs6 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockInVouchers_Warehouses_FromWarehouseId",
                table: "StockInVouchers");

            migrationBuilder.DropIndex(
                name: "IX_StockInVouchers_FromWarehouseId",
                table: "StockInVouchers");

            migrationBuilder.DropColumn(
                name: "FromWarehouseId",
                table: "StockInVouchers");

            migrationBuilder.AlterColumn<string>(
                name: "SourceType",
                table: "StockInVouchers",
                type: "varchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "SourceType",
                table: "StockInVouchers",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(30)",
                oldMaxLength: 30)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "FromWarehouseId",
                table: "StockInVouchers",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockInVouchers_FromWarehouseId",
                table: "StockInVouchers",
                column: "FromWarehouseId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockInVouchers_Warehouses_FromWarehouseId",
                table: "StockInVouchers",
                column: "FromWarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id");
        }
    }
}
