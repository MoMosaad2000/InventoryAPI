using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class Fixs4 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVoucherItems_Warehouses_ToWarehouseId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropIndex(
                name: "IX_StockOutVoucherItems_ToWarehouseId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropColumn(
                name: "DestinationType",
                table: "StockOutVoucherItems");

            migrationBuilder.DropColumn(
                name: "ToWarehouseId",
                table: "StockOutVoucherItems");

            migrationBuilder.AddColumn<string>(
                name: "ItemType",
                table: "StockOutVoucherItems",
                type: "varchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ItemType",
                table: "StockOutVoucherItems");

            migrationBuilder.AddColumn<string>(
                name: "DestinationType",
                table: "StockOutVoucherItems",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "ToWarehouseId",
                table: "StockOutVoucherItems",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockOutVoucherItems_ToWarehouseId",
                table: "StockOutVoucherItems",
                column: "ToWarehouseId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVoucherItems_Warehouses_ToWarehouseId",
                table: "StockOutVoucherItems",
                column: "ToWarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id");
        }
    }
}
