using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddFurnitureDelivery4 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MaterialIssues_Warehouses_ToWarehouseId",
                table: "MaterialIssues");

            migrationBuilder.AlterColumn<int>(
                name: "ToWarehouseId",
                table: "MaterialIssues",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "CustomerId",
                table: "MaterialIssues",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomerName",
                table: "MaterialIssues",
                type: "varchar(200)",
                maxLength: 200,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "DestinationType",
                table: "MaterialIssues",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddForeignKey(
                name: "FK_MaterialIssues_Warehouses_ToWarehouseId",
                table: "MaterialIssues",
                column: "ToWarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MaterialIssues_Warehouses_ToWarehouseId",
                table: "MaterialIssues");

            migrationBuilder.DropColumn(
                name: "CustomerId",
                table: "MaterialIssues");

            migrationBuilder.DropColumn(
                name: "CustomerName",
                table: "MaterialIssues");

            migrationBuilder.DropColumn(
                name: "DestinationType",
                table: "MaterialIssues");

            migrationBuilder.AlterColumn<int>(
                name: "ToWarehouseId",
                table: "MaterialIssues",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MaterialIssues_Warehouses_ToWarehouseId",
                table: "MaterialIssues",
                column: "ToWarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
