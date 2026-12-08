using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    // Generate the migration first so EF updates its model snapshot and Designer.
    // Then replace ONLY the generated Up/Down methods with the methods below.
    public partial class AddPurchaseInvoiceNumber : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "InvoiceNumber",
                table: "purchaseinvoices",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Preserve established numbers through 106. Renumber only later records.
            migrationBuilder.Sql(@"
CREATE TEMPORARY TABLE `tmp_purchase_invoice_number_map` AS
SELECT p.`Id`,
       CASE WHEN p.`Id` <= 106 THEN p.`Id`
            ELSE 106 + (SELECT COUNT(*) FROM `purchaseinvoices` q
                        WHERE q.`Id` > 106 AND q.`Id` <= p.`Id`)
       END AS `InvoiceNumber`
FROM `purchaseinvoices` p;");

            migrationBuilder.Sql(@"
UPDATE `purchaseinvoices` p
JOIN `tmp_purchase_invoice_number_map` m ON m.`Id` = p.`Id`
SET p.`InvoiceNumber` = m.`InvoiceNumber`;");

            migrationBuilder.Sql("DROP TEMPORARY TABLE `tmp_purchase_invoice_number_map`;");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_InvoiceNumber",
                table: "purchaseinvoices",
                column: "InvoiceNumber",
                unique: true);

            // Deliberately managed by this migration, not a business entity.
            migrationBuilder.Sql(@"
CREATE TABLE `purchaseinvoicenumbersequence` (
    `Id` INT NOT NULL,
    `NextNumber` INT NOT NULL,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB;");

            migrationBuilder.Sql(@"
INSERT INTO `purchaseinvoicenumbersequence` (`Id`, `NextNumber`)
SELECT 1, GREATEST(107, COALESCE(MAX(`InvoiceNumber`), 106) + 1)
FROM `purchaseinvoices`;");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE `purchaseinvoicenumbersequence`;");
            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_InvoiceNumber",
                table: "purchaseinvoices");
            migrationBuilder.DropColumn(
                name: "InvoiceNumber",
                table: "purchaseinvoices");
        }
    }
}
