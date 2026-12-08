using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddFurnitureDelivery2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockInVoucherItems_Products_ProductId",
                table: "StockInVoucherItems");

            migrationBuilder.DropForeignKey(
                name: "FK_WarehouseStocks_Products_ProductId",
                table: "WarehouseStocks");

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "WarehouseStocks",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "FinalProductId",
                table: "WarehouseStocks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ItemType",
                table: "WarehouseStocks",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "StockInVoucherItems",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "FinalProductId",
                table: "StockInVoucherItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ItemCode",
                table: "StockInVoucherItems",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ItemName",
                table: "StockInVoucherItems",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ItemType",
                table: "StockInVoucherItems",
                type: "varchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "MaterialIssueLines",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "FinalProductId",
                table: "MaterialIssueLines",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ItemType",
                table: "MaterialIssueLines",
                type: "varchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStocks_FinalProductId",
                table: "WarehouseStocks",
                column: "FinalProductId");

            migrationBuilder.CreateIndex(
                name: "IX_StockInVoucherItems_FinalProductId",
                table: "StockInVoucherItems",
                column: "FinalProductId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockInVoucherItems_FinalProducts_FinalProductId",
                table: "StockInVoucherItems",
                column: "FinalProductId",
                principalTable: "FinalProducts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockInVoucherItems_Products_ProductId",
                table: "StockInVoucherItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WarehouseStocks_FinalProducts_FinalProductId",
                table: "WarehouseStocks",
                column: "FinalProductId",
                principalTable: "FinalProducts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WarehouseStocks_Products_ProductId",
                table: "WarehouseStocks",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockInVoucherItems_FinalProducts_FinalProductId",
                table: "StockInVoucherItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockInVoucherItems_Products_ProductId",
                table: "StockInVoucherItems");

            migrationBuilder.DropForeignKey(
                name: "FK_WarehouseStocks_FinalProducts_FinalProductId",
                table: "WarehouseStocks");

            migrationBuilder.DropForeignKey(
                name: "FK_WarehouseStocks_Products_ProductId",
                table: "WarehouseStocks");

            migrationBuilder.DropIndex(
                name: "IX_WarehouseStocks_FinalProductId",
                table: "WarehouseStocks");

            migrationBuilder.DropIndex(
                name: "IX_StockInVoucherItems_FinalProductId",
                table: "StockInVoucherItems");

            migrationBuilder.DropColumn(
                name: "FinalProductId",
                table: "WarehouseStocks");

            migrationBuilder.DropColumn(
                name: "ItemType",
                table: "WarehouseStocks");

            migrationBuilder.DropColumn(
                name: "FinalProductId",
                table: "StockInVoucherItems");

            migrationBuilder.DropColumn(
                name: "ItemCode",
                table: "StockInVoucherItems");

            migrationBuilder.DropColumn(
                name: "ItemName",
                table: "StockInVoucherItems");

            migrationBuilder.DropColumn(
                name: "ItemType",
                table: "StockInVoucherItems");

            migrationBuilder.DropColumn(
                name: "FinalProductId",
                table: "MaterialIssueLines");

            migrationBuilder.DropColumn(
                name: "ItemType",
                table: "MaterialIssueLines");

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "WarehouseStocks",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "StockInVoucherItems",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "MaterialIssueLines",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StockInVoucherItems_Products_ProductId",
                table: "StockInVoucherItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WarehouseStocks_Products_ProductId",
                table: "WarehouseStocks",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
