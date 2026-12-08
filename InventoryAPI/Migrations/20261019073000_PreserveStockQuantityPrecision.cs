using InventoryAPI.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace InventoryAPI.Migrations
{
    [DbContext(typeof(InventoryDbContext))]
    [Migration("20261019073000_PreserveStockQuantityPrecision")]
    public class PreserveStockQuantityPrecision : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(name: "Quantity", table: "WarehouseStocks",
                type: "decimal(65,30)", nullable: false,
                oldClrType: typeof(decimal), oldType: "decimal(18,2)");
            migrationBuilder.AlterColumn<decimal>(name: "Quantity", table: "StockOutVoucherItems",
                type: "decimal(65,30)", nullable: false,
                oldClrType: typeof(decimal), oldType: "decimal(18,2)");
        }
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("لا يمكن تقليل دقة الكميات تلقائيًا بعد حفظ حركات كسرية؛ استخدم نسخة احتياطية وخطة رجوع مراجعة.");
        }
    }
}
