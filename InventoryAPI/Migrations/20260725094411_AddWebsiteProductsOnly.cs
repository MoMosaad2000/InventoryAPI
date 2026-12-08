using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    public partial class AddWebsiteProductsOnly : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WebsiteProducts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation(
                            "MySql:ValueGenerationStrategy",
                            MySqlValueGenerationStrategy.IdentityColumn),

                    PublicId = table.Column<Guid>(
                        type: "char(36)",
                        nullable: false,
                        collation: "ascii_general_ci"),

                    ProductCode = table.Column<string>(
                        type: "varchar(100)",
                        maxLength: 100,
                        nullable: false)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    Name = table.Column<string>(
                        type: "varchar(250)",
                        maxLength: 250,
                        nullable: false)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    Price = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false),

                    StockQuantity = table.Column<int>(
                        type: "int",
                        nullable: false),

                    CategoryId = table.Column<int>(
                        type: "int",
                        nullable: false),

                    Description = table.Column<string>(
                        type: "longtext",
                        nullable: true)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    PieceCount = table.Column<int>(
                        type: "int",
                        nullable: false),

                    Accessories = table.Column<string>(
                        type: "longtext",
                        nullable: true)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    MainImageUrl = table.Column<string>(
                        type: "varchar(1000)",
                        maxLength: 1000,
                        nullable: true)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    InstallationCatalogFileUrl = table.Column<string>(
                        type: "varchar(1000)",
                        maxLength: 1000,
                        nullable: true)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    InstallationVideoUrl = table.Column<string>(
                        type: "varchar(1000)",
                        maxLength: 1000,
                        nullable: true)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    SallaStoreUrl = table.Column<string>(
                        type: "varchar(1000)",
                        maxLength: 1000,
                        nullable: true)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    ReviewsContactUrl = table.Column<string>(
                        type: "varchar(1000)",
                        maxLength: 1000,
                        nullable: true)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    QrCodeImageUrl = table.Column<string>(
                        type: "varchar(1000)",
                        maxLength: 1000,
                        nullable: true)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    ProductPageUrl = table.Column<string>(
                        type: "varchar(1000)",
                        maxLength: 1000,
                        nullable: false)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    CreatedAt = table.Column<DateTime>(
                        type: "datetime(6)",
                        nullable: false),

                    UpdatedAt = table.Column<DateTime>(
                        type: "datetime(6)",
                        nullable: false),

                    IsActive = table.Column<bool>(
                        type: "tinyint(1)",
                        nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_WebsiteProducts",
                        x => x.Id);

                    table.ForeignKey(
                        name: "FK_WebsiteProducts_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation(
                    "MySql:CharSet",
                    "utf8mb4");

            migrationBuilder.CreateTable(
                name: "WebsiteProductImages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation(
                            "MySql:ValueGenerationStrategy",
                            MySqlValueGenerationStrategy.IdentityColumn),

                    PublicId = table.Column<Guid>(
                        type: "char(36)",
                        nullable: false,
                        collation: "ascii_general_ci"),

                    WebsiteProductId = table.Column<int>(
                        type: "int",
                        nullable: false),

                    ImageUrl = table.Column<string>(
                        type: "varchar(1000)",
                        maxLength: 1000,
                        nullable: false)
                        .Annotation(
                            "MySql:CharSet",
                            "utf8mb4"),

                    SortOrder = table.Column<int>(
                        type: "int",
                        nullable: false),

                    CreatedAt = table.Column<DateTime>(
                        type: "datetime(6)",
                        nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_WebsiteProductImages",
                        x => x.Id);

                    table.ForeignKey(
                        name: "FK_WebsiteProductImages_WebsiteProducts_WebsiteProductId",
                        column: x => x.WebsiteProductId,
                        principalTable: "WebsiteProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation(
                    "MySql:CharSet",
                    "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteProducts_CategoryId",
                table: "WebsiteProducts",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteProducts_ProductCode",
                table: "WebsiteProducts",
                column: "ProductCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteProducts_PublicId",
                table: "WebsiteProducts",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteProductImages_PublicId",
                table: "WebsiteProductImages",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteProductImages_WebsiteProductId",
                table: "WebsiteProductImages",
                column: "WebsiteProductId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WebsiteProductImages");

            migrationBuilder.DropTable(
                name: "WebsiteProducts");
        }
    }
}