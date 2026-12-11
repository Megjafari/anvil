using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Anvil.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RepositoryCommands : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BuildCommand",
                table: "repositories",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TestCommand",
                table: "repositories",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BuildCommand",
                table: "repositories");

            migrationBuilder.DropColumn(
                name: "TestCommand",
                table: "repositories");
        }
    }
}
