using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HomeVision.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Appearance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "appearance",
                table: "project_versions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_derived_from_listing",
                table: "project_versions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "appearance",
                table: "listings",
                type: "jsonb",
                nullable: true);

            // Раньше копию узнавали по проекту и номеру версии 1. Остальные версии таких проектов — свои запуски
            migrationBuilder.Sql("""
                UPDATE project_versions AS v
                SET is_derived_from_listing = true
                FROM projects AS p
                WHERE p.id = v.project_id AND p.source_listing_id IS NOT NULL AND v.number = 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "appearance",
                table: "project_versions");

            migrationBuilder.DropColumn(
                name: "is_derived_from_listing",
                table: "project_versions");

            migrationBuilder.DropColumn(
                name: "appearance",
                table: "listings");
        }
    }
}
