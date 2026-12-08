using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class technicalspecifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SalesDepartmentId",
                table: "SalesOrder",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SalesmanId",
                table: "SalesOrder",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SalesmanId",
                table: "Quotations",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CustomerTechnicalSpecifications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    SalesOrderId = table.Column<int>(type: "int", nullable: false),
                    OrderNumber = table.Column<int>(type: "int", nullable: false),
                    SalesmanId = table.Column<int>(type: "int", nullable: false),
                    RepresentativeName = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer01 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer02 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer03 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer04 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer05 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer06 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer07 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer08 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer09 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer10 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer11 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer12 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer13 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer14 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Answer15 = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SignatureDataUrl = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsFinalized = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    FinalizedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    FinalizedByUserId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerTechnicalSpecifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerTechnicalSpecifications_SalesOrder_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "SalesOrder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerTechnicalSpecifications_Salesmen_SalesmanId",
                        column: x => x.SalesmanId,
                        principalTable: "Salesmen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerTechnicalSpecifications_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "CustomerTechnicalSpecificationAttachments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CustomerTechnicalSpecificationId = table.Column<int>(type: "int", nullable: false),
                    OriginalFileName = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StoredFileName = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ContentType = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FileUrl = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FileSize = table.Column<long>(type: "bigint", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerTechnicalSpecificationAttachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerTechnicalSpecificationAttachments_CustomerTechnicalS~",
                        column: x => x.CustomerTechnicalSpecificationId,
                        principalTable: "CustomerTechnicalSpecifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrder_SalesDepartmentId",
                table: "SalesOrder",
                column: "SalesDepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrder_SalesmanId",
                table: "SalesOrder",
                column: "SalesmanId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_SalesmanId",
                table: "Quotations",
                column: "SalesmanId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerTechnicalSpecificationAttachments_CustomerTechnicalS~",
                table: "CustomerTechnicalSpecificationAttachments",
                column: "CustomerTechnicalSpecificationId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerTechnicalSpecifications_CreatedByUserId",
                table: "CustomerTechnicalSpecifications",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerTechnicalSpecifications_OrderNumber",
                table: "CustomerTechnicalSpecifications",
                column: "OrderNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerTechnicalSpecifications_SalesOrderId",
                table: "CustomerTechnicalSpecifications",
                column: "SalesOrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerTechnicalSpecifications_SalesmanId",
                table: "CustomerTechnicalSpecifications",
                column: "SalesmanId");

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Salesmen_SalesmanId",
                table: "Quotations",
                column: "SalesmanId",
                principalTable: "Salesmen",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrder_SalesDepartments_SalesDepartmentId",
                table: "SalesOrder",
                column: "SalesDepartmentId",
                principalTable: "SalesDepartments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrder_Salesmen_SalesmanId",
                table: "SalesOrder",
                column: "SalesmanId",
                principalTable: "Salesmen",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Salesmen_SalesmanId",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrder_SalesDepartments_SalesDepartmentId",
                table: "SalesOrder");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrder_Salesmen_SalesmanId",
                table: "SalesOrder");

            migrationBuilder.DropTable(
                name: "CustomerTechnicalSpecificationAttachments");

            migrationBuilder.DropTable(
                name: "CustomerTechnicalSpecifications");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrder_SalesDepartmentId",
                table: "SalesOrder");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrder_SalesmanId",
                table: "SalesOrder");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_SalesmanId",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "SalesDepartmentId",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "SalesmanId",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "SalesmanId",
                table: "Quotations");
        }
    }
}
