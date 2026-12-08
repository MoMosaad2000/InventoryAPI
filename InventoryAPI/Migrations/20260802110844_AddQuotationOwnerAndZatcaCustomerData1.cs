using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddQuotationOwnerAndZatcaCustomerData1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WebsiteProducts_Categories_CategoryId",
                table: "WebsiteProducts");

            migrationBuilder.RenameColumn(
                name: "CategoryId",
                table: "WebsiteProducts",
                newName: "SubCategoryId");

            migrationBuilder.RenameIndex(
                name: "IX_WebsiteProducts_CategoryId",
                table: "WebsiteProducts",
                newName: "IX_WebsiteProducts_SubCategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_WebsiteProducts_SubCategories_SubCategoryId",
                table: "WebsiteProducts",
                column: "SubCategoryId",
                principalTable: "SubCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WebsiteProducts_SubCategories_SubCategoryId",
                table: "WebsiteProducts");

            migrationBuilder.RenameColumn(
                name: "SubCategoryId",
                table: "WebsiteProducts",
                newName: "CategoryId");

            migrationBuilder.RenameIndex(
                name: "IX_WebsiteProducts_SubCategoryId",
                table: "WebsiteProducts",
                newName: "IX_WebsiteProducts_CategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_WebsiteProducts_Categories_CategoryId",
                table: "WebsiteProducts",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
