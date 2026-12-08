using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddFurnitureDeliveryVoucher18 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVoucherItems_Products_ProductId",
                table: "StockOutVoucherItems");

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "StockOutVoucherItems",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "FinalProductId",
                table: "StockOutVoucherItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductCode",
                table: "StockOutVoucherItems",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ProductName",
                table: "StockOutVoucherItems",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Unit",
                table: "StockOutVoucherItems",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "SalesDepartment",
                table: "SalesOrder",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "longtext",
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "SalesChannel",
                table: "SalesOrder",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "MainCategoryName",
                table: "FinalProducts",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "SubCategoryName",
                table: "FinalProducts",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_StockOutVoucherItems_FinalProductId",
                table: "StockOutVoucherItems",
                column: "FinalProductId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVoucherItems_FinalProducts_FinalProductId",
                table: "StockOutVoucherItems",
                column: "FinalProductId",
                principalTable: "FinalProducts",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVoucherItems_Products_ProductId",
                table: "StockOutVoucherItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVoucherItems_FinalProducts_FinalProductId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVoucherItems_Products_ProductId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropIndex(
                name: "IX_StockOutVoucherItems_FinalProductId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropColumn(
                name: "FinalProductId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropColumn(
                name: "ProductCode",
                table: "StockOutVoucherItems");

            migrationBuilder.DropColumn(
                name: "ProductName",
                table: "StockOutVoucherItems");

            migrationBuilder.DropColumn(
                name: "Unit",
                table: "StockOutVoucherItems");

            migrationBuilder.DropColumn(
                name: "MainCategoryName",
                table: "FinalProducts");

            migrationBuilder.DropColumn(
                name: "SubCategoryName",
                table: "FinalProducts");

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "StockOutVoucherItems",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "SalesDepartment",
                table: "SalesOrder",
                type: "longtext",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(100)",
                oldMaxLength: 100,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "SalesChannel",
                table: "SalesOrder",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(100)",
                oldMaxLength: 100)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVoucherItems_Products_ProductId",
                table: "StockOutVoucherItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
