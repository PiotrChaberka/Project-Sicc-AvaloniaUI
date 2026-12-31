using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Project_SICC.Migrations
{
    /// <inheritdoc />
    public partial class BusinessClientsAndIssuerProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Clients is a legacy externally-created table excluded from EF model migrations.
            // Add these columns explicitly; existing individual profiles are preserved.
            migrationBuilder.AddColumn<bool>(name: "IsBusiness", table: "Clients",
                type: "boolean", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<string>(name: "CompanyName", table: "Clients",
                type: "text", nullable: true);
            migrationBuilder.AddColumn<string>(name: "TaxIdentifier", table: "Clients",
                type: "text", nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsIssuer",
                table: "Contractors",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "TaxIdentifier", table: "Clients");
            migrationBuilder.DropColumn(name: "CompanyName", table: "Clients");
            migrationBuilder.DropColumn(name: "IsBusiness", table: "Clients");

            migrationBuilder.DropColumn(
                name: "IsIssuer",
                table: "Contractors");
        }
    }
}
