using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Project_SICC.Migrations
{
    /// <inheritdoc />
    public partial class ContractorBillingAndSafeDelete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Contracts_Contractors_ContractorID",
                table: "Contracts");

            migrationBuilder.AddColumn<string>(
                name: "BillingAddress",
                table: "Contractors",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Contractors",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "Contractors",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PostalCode",
                table: "Contractors",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TaxIdentifier",
                table: "Contractors",
                type: "text",
                nullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Contracts_Contractors_ContractorID",
                table: "Contracts",
                column: "ContractorID",
                principalTable: "Contractors",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Contracts_Contractors_ContractorID",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "BillingAddress",
                table: "Contractors");

            migrationBuilder.DropColumn(
                name: "City",
                table: "Contractors");

            migrationBuilder.DropColumn(
                name: "Country",
                table: "Contractors");

            migrationBuilder.DropColumn(
                name: "PostalCode",
                table: "Contractors");

            migrationBuilder.DropColumn(
                name: "TaxIdentifier",
                table: "Contractors");

            migrationBuilder.AddForeignKey(
                name: "FK_Contracts_Contractors_ContractorID",
                table: "Contracts",
                column: "ContractorID",
                principalTable: "Contractors",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
