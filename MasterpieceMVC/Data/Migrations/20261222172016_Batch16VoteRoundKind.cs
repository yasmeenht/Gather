using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class Batch16VoteRoundKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_tie_revote",
                table: "vote_rounds",
                type: "bit",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_tie_revote",
                table: "vote_rounds");
        }
    }
}
