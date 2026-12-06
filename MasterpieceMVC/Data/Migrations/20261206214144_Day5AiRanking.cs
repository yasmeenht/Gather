using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class Day5AiRanking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_recommendations_json",
                table: "recommendations");

            migrationBuilder.AddColumn<string>(
                name: "rank_note",
                table: "recommendations",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ranked_by",
                table: "recommendations",
                type: "varchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "rules");

            migrationBuilder.AddColumn<string>(
                name: "rule_scores",
                table: "recommendations",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "wish_focus",
                table: "preferences",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_recommendations_json",
                table: "recommendations",
                sql: "(reasons IS NULL OR ISJSON(reasons) = 1) AND (scores IS NULL OR ISJSON(scores) = 1) AND (rule_scores IS NULL OR ISJSON(rule_scores) = 1)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_recommendations_ranked_by",
                table: "recommendations",
                sql: "ranked_by IN ('rules', 'groq', 'fake')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_preferences_wish_focus_json",
                table: "preferences",
                sql: "ISJSON(wish_focus) = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_recommendations_json",
                table: "recommendations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_recommendations_ranked_by",
                table: "recommendations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_preferences_wish_focus_json",
                table: "preferences");

            migrationBuilder.DropColumn(
                name: "rank_note",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "ranked_by",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "rule_scores",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "wish_focus",
                table: "preferences");

            migrationBuilder.AddCheckConstraint(
                name: "CK_recommendations_json",
                table: "recommendations",
                sql: "(reasons IS NULL OR ISJSON(reasons) = 1) AND (scores IS NULL OR ISJSON(scores) = 1)");
        }
    }
}
