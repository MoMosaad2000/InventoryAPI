using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryAPI.Migrations
{
    /// <inheritdoc />
    public partial class Fixs8 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApprovalClientName",
                table: "SalesOrder",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovalDate",
                table: "SalesOrder",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApprovalDateText",
                table: "SalesOrder",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ApprovalIdentityNumber",
                table: "SalesOrder",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ApprovalMobile",
                table: "SalesOrder",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ApprovalSignature",
                table: "SalesOrder",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ApprovalSignerRole",
                table: "SalesOrder",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ApprovalStamp",
                table: "SalesOrder",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApprovalClientName",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "ApprovalDate",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "ApprovalDateText",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "ApprovalIdentityNumber",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "ApprovalMobile",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "ApprovalSignature",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "ApprovalSignerRole",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "ApprovalStamp",
                table: "SalesOrder");
        }
    }
}
