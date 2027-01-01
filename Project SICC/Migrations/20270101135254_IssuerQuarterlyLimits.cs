using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Project_SICC.Migrations
{
    /// <inheritdoc />
    public partial class IssuerQuarterlyLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IssuerLimitsJson",
                table: "Contractors",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IssuerLimitsJson",
                table: "Contractors");
        }
    }
}
