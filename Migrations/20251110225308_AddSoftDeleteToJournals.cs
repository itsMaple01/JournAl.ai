using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JournAl.ai.Migrations
{
    /// <inheritdoc />
    public partial class AddSoftDeleteToJournals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "Journals",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Journals",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Journals");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Journals");
        }
    }
}
