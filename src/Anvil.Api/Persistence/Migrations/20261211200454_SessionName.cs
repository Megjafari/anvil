using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Anvil.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SessionName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "sessions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Name",
                table: "sessions");
        }
    }
}
