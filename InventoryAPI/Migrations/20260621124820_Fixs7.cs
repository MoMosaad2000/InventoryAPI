using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class Fixs7 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReceiverDeliveryDateTimeDrawing",
                table: "FurnitureDeliveryVouchers",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ReceiverFullNameDrawing",
                table: "FurnitureDeliveryVouchers",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ReceiverIdentityDrawing",
                table: "FurnitureDeliveryVouchers",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ReceiverMobileDrawing",
                table: "FurnitureDeliveryVouchers",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ReceiverRole",
                table: "FurnitureDeliveryVouchers",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReceiverDeliveryDateTimeDrawing",
                table: "FurnitureDeliveryVouchers");

            migrationBuilder.DropColumn(
                name: "ReceiverFullNameDrawing",
                table: "FurnitureDeliveryVouchers");

            migrationBuilder.DropColumn(
                name: "ReceiverIdentityDrawing",
                table: "FurnitureDeliveryVouchers");

            migrationBuilder.DropColumn(
                name: "ReceiverMobileDrawing",
                table: "FurnitureDeliveryVouchers");

            migrationBuilder.DropColumn(
                name: "ReceiverRole",
                table: "FurnitureDeliveryVouchers");
        }
    }
}
