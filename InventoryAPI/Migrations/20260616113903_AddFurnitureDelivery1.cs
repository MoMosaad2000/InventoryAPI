using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddFurnitureDelivery1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockTransferItems_Products_ProductId",
                table: "StockTransferItems");

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "StockTransferItems",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "FinalProductId",
                table: "StockTransferItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ItemCode",
                table: "StockTransferItems",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ItemName",
                table: "StockTransferItems",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ItemType",
                table: "StockTransferItems",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferItems_FinalProductId",
                table: "StockTransferItems",
                column: "FinalProductId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransferItems_FinalProducts_FinalProductId",
                table: "StockTransferItems",
                column: "FinalProductId",
                principalTable: "FinalProducts",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransferItems_Products_ProductId",
                table: "StockTransferItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockTransferItems_FinalProducts_FinalProductId",
                table: "StockTransferItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockTransferItems_Products_ProductId",
                table: "StockTransferItems");

            migrationBuilder.DropIndex(
                name: "IX_StockTransferItems_FinalProductId",
                table: "StockTransferItems");

            migrationBuilder.DropColumn(
                name: "FinalProductId",
                table: "StockTransferItems");

            migrationBuilder.DropColumn(
                name: "ItemCode",
                table: "StockTransferItems");

            migrationBuilder.DropColumn(
                name: "ItemName",
                table: "StockTransferItems");

            migrationBuilder.DropColumn(
                name: "ItemType",
                table: "StockTransferItems");

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "StockTransferItems",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransferItems_Products_ProductId",
                table: "StockTransferItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
