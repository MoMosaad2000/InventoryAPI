using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class technicalspecifications2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "CustomerTechnicalSpecifications",
                keyColumn: "SignatureDataUrl",
                keyValue: null,
                column: "SignatureDataUrl",
                value: "");

            migrationBuilder.AlterColumn<string>(
                name: "SignatureDataUrl",
                table: "CustomerTechnicalSpecifications",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext",
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "RequestNumber",
                table: "CustomerTechnicalSpecifications",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerTechnicalSpecifications_RequestNumber",
                table: "CustomerTechnicalSpecifications",
                column: "RequestNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerTechnicalSpecifications_RequestNumber",
                table: "CustomerTechnicalSpecifications");

            migrationBuilder.DropColumn(
                name: "RequestNumber",
                table: "CustomerTechnicalSpecifications");

            migrationBuilder.AlterColumn<string>(
                name: "SignatureDataUrl",
                table: "CustomerTechnicalSpecifications",
                type: "longtext",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
