using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace fishTankAPI.Migrations
{
    /// <inheritdoc />
    public partial class tieImageToDevice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "deviceId",
                table: "images",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "deviceId",
                table: "images");
        }
    }
}
