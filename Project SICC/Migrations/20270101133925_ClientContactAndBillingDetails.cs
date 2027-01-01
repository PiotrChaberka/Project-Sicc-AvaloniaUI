using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Project_SICC.Migrations
{
    /// <inheritdoc />
    public partial class ClientContactAndBillingDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Clients pre-dates EF migrations and is intentionally excluded from scaffolding.
            migrationBuilder.AddColumn<string>(name: "BillingAddress", table: "Clients", type: "text", nullable: true);
            migrationBuilder.AddColumn<string>(name: "Email", table: "Clients", type: "text", nullable: true);
            migrationBuilder.AddColumn<string>(name: "PhoneNumber", table: "Clients", type: "text", nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "BillingAddress", table: "Clients");
            migrationBuilder.DropColumn(name: "Email", table: "Clients");
            migrationBuilder.DropColumn(name: "PhoneNumber", table: "Clients");
        }
    }
}
