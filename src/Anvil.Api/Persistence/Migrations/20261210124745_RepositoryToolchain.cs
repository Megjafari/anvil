using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Anvil.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RepositoryToolchain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Toolchain",
                table: "repositories",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "None");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Toolchain",
                table: "repositories");
        }
    }
}
