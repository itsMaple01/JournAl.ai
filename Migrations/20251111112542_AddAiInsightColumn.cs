using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JournAl.ai.Migrations
{
    /// <inheritdoc />
    public partial class AddAiInsightColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AiInsight",
                table: "Journals",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AiInsight",
                table: "Journals");
        }
    }
}
