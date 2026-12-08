using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddQuotationOwnerAndZatcaCustomerData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AdditionalNumber",
                table: "Quotations",
                type: "varchar(4)",
                maxLength: 4,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "BuildingNumber",
                table: "Quotations",
                type: "varchar(4)",
                maxLength: 4,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Quotations",
                type: "varchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "Quotations",
                type: "varchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "CreatedByUserId",
                table: "Quotations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomerType",
                table: "Quotations",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Individual")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "District",
                table: "Quotations",
                type: "varchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "PostalCode",
                table: "Quotations",
                type: "varchar(5)",
                maxLength: 5,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Street",
                table: "Quotations",
                type: "varchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_CreatedByUserId",
                table: "Quotations",
                column: "CreatedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Users_CreatedByUserId",
                table: "Quotations",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Users_CreatedByUserId",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_CreatedByUserId",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "AdditionalNumber",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "BuildingNumber",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "City",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "Country",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "CustomerType",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "District",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "PostalCode",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "Street",
                table: "Quotations");
        }
    }
}
