using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HomeVision.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ToiletAndBoiler : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "room_types",
                columns: new[] { "id", "code", "default_area_mm2", "min_area_mm2", "min_width_mm", "name", "needs_window" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0000-000000000013"), "toilet", 2500000L, 1800000L, 1200, "Туалет", false },
                    { new Guid("00000000-0000-0000-0000-000000000014"), "boiler", 7000000L, 6000000L, 2000, "Котельная", true }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "room_types",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000013"));

            migrationBuilder.DeleteData(
                table: "room_types",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000014"));
        }
    }
}
