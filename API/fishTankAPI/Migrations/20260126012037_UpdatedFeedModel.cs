using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace fishTankAPI.Migrations
{
    /// <inheritdoc />
    public partial class UpdatedFeedModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "feeds",
                keyColumn: "id",
                keyValue: 1);

            migrationBuilder.DropColumn(
                name: "shouldFeed",
                table: "feeds");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "shouldFeed",
                table: "feeds",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.InsertData(
                table: "feeds",
                columns: new[] { "id", "interval", "lastFed", "shouldFeed" },
                values: new object[] { 1, 0, new DateTime(2025, 11, 19, 20, 48, 0, 0, DateTimeKind.Utc), false });
        }
    }
}
