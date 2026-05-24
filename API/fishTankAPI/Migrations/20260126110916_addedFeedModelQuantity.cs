using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace fishTankAPI.Migrations
{
    /// <inheritdoc />
    public partial class addedFeedModelQuantity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "quantity",
                table: "feeds",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "quantity",
                table: "feeds");
        }
    }
}
