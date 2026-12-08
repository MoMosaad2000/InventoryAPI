using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesmenDepartmentsManyToMany12 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "WarehouseKeeperName",
                table: "StockTransfers",
                newName: "WarehouseKeeperSignature");

            migrationBuilder.RenameColumn(
                name: "WarehouseKeeperName",
                table: "StockInVouchers",
                newName: "WarehouseKeeperSignature");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "WarehouseKeeperSignature",
                table: "StockTransfers",
                newName: "WarehouseKeeperName");

            migrationBuilder.RenameColumn(
                name: "WarehouseKeeperSignature",
                table: "StockInVouchers",
                newName: "WarehouseKeeperName");
        }
    }
}
