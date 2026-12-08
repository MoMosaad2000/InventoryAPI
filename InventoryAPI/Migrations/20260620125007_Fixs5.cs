using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class Fixs5 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SupplierId",
                table: "StockOutVouchers",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SupplierId",
                table: "StockOutVoucherItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CustomerId",
                table: "StockInVouchers",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CustomerId",
                table: "StockInVoucherItems",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockOutVouchers_SupplierId",
                table: "StockOutVouchers",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_StockOutVoucherItems_SupplierId",
                table: "StockOutVoucherItems",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_StockInVouchers_CustomerId",
                table: "StockInVouchers",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_StockInVoucherItems_CustomerId",
                table: "StockInVoucherItems",
                column: "CustomerId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockInVoucherItems_Customers_CustomerId",
                table: "StockInVoucherItems",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StockInVouchers_Customers_CustomerId",
                table: "StockInVouchers",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVoucherItems_Suppliers_SupplierId",
                table: "StockOutVoucherItems",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVouchers_Suppliers_SupplierId",
                table: "StockOutVouchers",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockInVoucherItems_Customers_CustomerId",
                table: "StockInVoucherItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockInVouchers_Customers_CustomerId",
                table: "StockInVouchers");

            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVoucherItems_Suppliers_SupplierId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVouchers_Suppliers_SupplierId",
                table: "StockOutVouchers");

            migrationBuilder.DropIndex(
                name: "IX_StockOutVouchers_SupplierId",
                table: "StockOutVouchers");

            migrationBuilder.DropIndex(
                name: "IX_StockOutVoucherItems_SupplierId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropIndex(
                name: "IX_StockInVouchers_CustomerId",
                table: "StockInVouchers");

            migrationBuilder.DropIndex(
                name: "IX_StockInVoucherItems_CustomerId",
                table: "StockInVoucherItems");

            migrationBuilder.DropColumn(
                name: "SupplierId",
                table: "StockOutVouchers");

            migrationBuilder.DropColumn(
                name: "SupplierId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropColumn(
                name: "CustomerId",
                table: "StockInVouchers");

            migrationBuilder.DropColumn(
                name: "CustomerId",
                table: "StockInVoucherItems");
        }
    }
}
