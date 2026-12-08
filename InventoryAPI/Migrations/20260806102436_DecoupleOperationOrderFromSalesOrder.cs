using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class DecoupleOperationOrderFromSalesOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreationDate",
                table: "OperationOrders");

            migrationBuilder.RenameColumn(
                name: "ExpirationDate",
                table: "OperationOrders",
                newName: "ProductionDate");

            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAt",
                table: "OperationOrders",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CustomerId",
                table: "OperationOrders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsClosed",
                table: "OperationOrders",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "SalesOrderDate",
                table: "OperationOrders",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OperationOrderId",
                table: "OperationCosts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_OperationOrders_CustomerId",
                table: "OperationOrders",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_OperationOrders_OrderNumber",
                table: "OperationOrders",
                column: "OrderNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OperationCosts_OperationOrderId",
                table: "OperationCosts",
                column: "OperationOrderId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_OperationCosts_OperationOrders_OperationOrderId",
                table: "OperationCosts",
                column: "OperationOrderId",
                principalTable: "OperationOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OperationOrders_Customers_CustomerId",
                table: "OperationOrders",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OperationCosts_OperationOrders_OperationOrderId",
                table: "OperationCosts");

            migrationBuilder.DropForeignKey(
                name: "FK_OperationOrders_Customers_CustomerId",
                table: "OperationOrders");

            migrationBuilder.DropIndex(
                name: "IX_OperationOrders_CustomerId",
                table: "OperationOrders");

            migrationBuilder.DropIndex(
                name: "IX_OperationOrders_OrderNumber",
                table: "OperationOrders");

            migrationBuilder.DropIndex(
                name: "IX_OperationCosts_OperationOrderId",
                table: "OperationCosts");

            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "OperationOrders");

            migrationBuilder.DropColumn(
                name: "CustomerId",
                table: "OperationOrders");

            migrationBuilder.DropColumn(
                name: "IsClosed",
                table: "OperationOrders");

            migrationBuilder.DropColumn(
                name: "SalesOrderDate",
                table: "OperationOrders");

            migrationBuilder.DropColumn(
                name: "OperationOrderId",
                table: "OperationCosts");

            migrationBuilder.RenameColumn(
                name: "ProductionDate",
                table: "OperationOrders",
                newName: "ExpirationDate");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreationDate",
                table: "OperationOrders",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));
        }
    }
}
