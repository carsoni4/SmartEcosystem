using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace fishTankAPI.Migrations
{
    /// <inheritdoc />
    public partial class feedChangesFinal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "lastFed",
                table: "feeds");

            migrationBuilder.DropColumn(
                name: "quantity",
                table: "feeds");

            migrationBuilder.RenameColumn(
                name: "userId",
                table: "feeds",
                newName: "rotations");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "rotations",
                table: "feeds",
                newName: "userId");

            migrationBuilder.AddColumn<DateTime>(
                name: "lastFed",
                table: "feeds",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "quantity",
                table: "feeds",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }
    }
}
