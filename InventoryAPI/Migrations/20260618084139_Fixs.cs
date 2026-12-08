using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class Fixs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockInVoucherItems_Suppliers_SupplierId",
                table: "StockInVoucherItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVoucherItems_Customers_CustomerId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVouchers_Customers_CustomerId",
                table: "StockOutVouchers");

            migrationBuilder.AlterColumn<int>(
                name: "CustomerId",
                table: "StockOutVouchers",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "DestinationType",
                table: "StockOutVouchers",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "ToWarehouseId",
                table: "StockOutVouchers",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CustomerId",
                table: "StockOutVoucherItems",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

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

            migrationBuilder.AddColumn<int>(
                name: "FromWarehouseId",
                table: "StockInVouchers",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceType",
                table: "StockInVouchers",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<int>(
                name: "SupplierId",
                table: "StockInVoucherItems",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.CreateIndex(
                name: "IX_StockOutVouchers_ToWarehouseId",
                table: "StockOutVouchers",
                column: "ToWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_StockOutVoucherItems_ToWarehouseId",
                table: "StockOutVoucherItems",
                column: "ToWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_StockInVouchers_FromWarehouseId",
                table: "StockInVouchers",
                column: "FromWarehouseId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockInVoucherItems_Suppliers_SupplierId",
                table: "StockInVoucherItems",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StockInVouchers_Warehouses_FromWarehouseId",
                table: "StockInVouchers",
                column: "FromWarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVoucherItems_Customers_CustomerId",
                table: "StockOutVoucherItems",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVoucherItems_Warehouses_ToWarehouseId",
                table: "StockOutVoucherItems",
                column: "ToWarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVouchers_Customers_CustomerId",
                table: "StockOutVouchers",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVouchers_Warehouses_ToWarehouseId",
                table: "StockOutVouchers",
                column: "ToWarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockInVoucherItems_Suppliers_SupplierId",
                table: "StockInVoucherItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockInVouchers_Warehouses_FromWarehouseId",
                table: "StockInVouchers");

            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVoucherItems_Customers_CustomerId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVoucherItems_Warehouses_ToWarehouseId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVouchers_Customers_CustomerId",
                table: "StockOutVouchers");

            migrationBuilder.DropForeignKey(
                name: "FK_StockOutVouchers_Warehouses_ToWarehouseId",
                table: "StockOutVouchers");

            migrationBuilder.DropIndex(
                name: "IX_StockOutVouchers_ToWarehouseId",
                table: "StockOutVouchers");

            migrationBuilder.DropIndex(
                name: "IX_StockOutVoucherItems_ToWarehouseId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropIndex(
                name: "IX_StockInVouchers_FromWarehouseId",
                table: "StockInVouchers");

            migrationBuilder.DropColumn(
                name: "DestinationType",
                table: "StockOutVouchers");

            migrationBuilder.DropColumn(
                name: "ToWarehouseId",
                table: "StockOutVouchers");

            migrationBuilder.DropColumn(
                name: "DestinationType",
                table: "StockOutVoucherItems");

            migrationBuilder.DropColumn(
                name: "ToWarehouseId",
                table: "StockOutVoucherItems");

            migrationBuilder.DropColumn(
                name: "FromWarehouseId",
                table: "StockInVouchers");

            migrationBuilder.DropColumn(
                name: "SourceType",
                table: "StockInVouchers");

            migrationBuilder.AlterColumn<int>(
                name: "CustomerId",
                table: "StockOutVouchers",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CustomerId",
                table: "StockOutVoucherItems",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "SupplierId",
                table: "StockInVoucherItems",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StockInVoucherItems_Suppliers_SupplierId",
                table: "StockInVoucherItems",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVoucherItems_Customers_CustomerId",
                table: "StockOutVoucherItems",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_StockOutVouchers_Customers_CustomerId",
                table: "StockOutVouchers",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
