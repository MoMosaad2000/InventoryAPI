using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class Fixs9 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApprovalDate",
                table: "SalesOrder");

            migrationBuilder.RenameColumn(
                name: "ApprovalStamp",
                table: "SalesOrder",
                newName: "LegalStampImage");

            migrationBuilder.RenameColumn(
                name: "ApprovalSignerRole",
                table: "SalesOrder",
                newName: "LegalSignerRole");

            migrationBuilder.RenameColumn(
                name: "ApprovalSignature",
                table: "SalesOrder",
                newName: "LegalSignatureImage");

            migrationBuilder.RenameColumn(
                name: "ApprovalMobile",
                table: "SalesOrder",
                newName: "LegalMobileImage");

            migrationBuilder.RenameColumn(
                name: "ApprovalIdentityNumber",
                table: "SalesOrder",
                newName: "LegalIdentityImage");

            migrationBuilder.RenameColumn(
                name: "ApprovalDateText",
                table: "SalesOrder",
                newName: "LegalCustomerNameImage");

            migrationBuilder.RenameColumn(
                name: "ApprovalClientName",
                table: "SalesOrder",
                newName: "LegalApprovalDateImage");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "LegalStampImage",
                table: "SalesOrder",
                newName: "ApprovalStamp");

            migrationBuilder.RenameColumn(
                name: "LegalSignerRole",
                table: "SalesOrder",
                newName: "ApprovalSignerRole");

            migrationBuilder.RenameColumn(
                name: "LegalSignatureImage",
                table: "SalesOrder",
                newName: "ApprovalSignature");

            migrationBuilder.RenameColumn(
                name: "LegalMobileImage",
                table: "SalesOrder",
                newName: "ApprovalMobile");

            migrationBuilder.RenameColumn(
                name: "LegalIdentityImage",
                table: "SalesOrder",
                newName: "ApprovalIdentityNumber");

            migrationBuilder.RenameColumn(
                name: "LegalCustomerNameImage",
                table: "SalesOrder",
                newName: "ApprovalDateText");

            migrationBuilder.RenameColumn(
                name: "LegalApprovalDateImage",
                table: "SalesOrder",
                newName: "ApprovalClientName");

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovalDate",
                table: "SalesOrder",
                type: "datetime(6)",
                nullable: true);
        }
    }
}
