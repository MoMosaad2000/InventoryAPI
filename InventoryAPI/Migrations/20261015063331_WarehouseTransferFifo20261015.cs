using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class WarehouseTransferFifo20261015 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FifoAllocationsJson",
                table: "StockTransferItems",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "FifoTotalCost",
                table: "StockTransferItems",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FifoAllocationsJson",
                table: "StockOutVoucherItems",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<decimal>(
                name: "RemainingQuantity",
                table: "StockInVoucherItems",
                type: "decimal(18,6)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FifoAllocationsJson",
                table: "StockTransferItems");

            migrationBuilder.DropColumn(
                name: "FifoTotalCost",
                table: "StockTransferItems");

            migrationBuilder.DropColumn(
                name: "FifoAllocationsJson",
                table: "StockOutVoucherItems");

            migrationBuilder.AlterColumn<int>(
                name: "RemainingQuantity",
                table: "StockInVoucherItems",
                type: "int",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,6)");
        }
    }
}
