using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Project_SICC.Migrations
{
    /// <inheritdoc />
    public partial class SimplifiedSalesLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QuarterlyRevenueLimits",
                columns: table => new
                {
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Source = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuarterlyRevenueLimits", x => x.Year);
                    table.CheckConstraint("CK_QuarterlyRevenueLimits_Positive", "\"Amount\" > 0");
                    table.CheckConstraint("CK_QuarterlyRevenueLimits_Year", "\"Year\" BETWEEN 2000 AND 2100");
                });

            migrationBuilder.CreateTable(
                name: "SimplifiedSales",
                columns: table => new
                {
                    ID = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IssuerContractorId = table.Column<int>(type: "integer", nullable: false),
                    BuyerClientId = table.Column<int>(type: "integer", nullable: false),
                    IssuerName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    BuyerName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    IssuerTaxIdentifier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    BuyerTaxIdentifier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SaleDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AmountDue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    DocumentReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsVoided = table.Column<bool>(type: "boolean", nullable: false),
                    VoidedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VoidReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SimplifiedSales", x => x.ID);
                    table.CheckConstraint("CK_SimplifiedSales_DateRange", "\"SaleDate\" >= DATE '2000-01-01' AND \"SaleDate\" <= DATE '2100-12-31'");
                    table.CheckConstraint("CK_SimplifiedSales_PositiveDue", "\"AmountDue\" > 0");
                    table.ForeignKey(
                        name: "FK_SimplifiedSales_Clients_BuyerClientId",
                        column: x => x.BuyerClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SimplifiedSales_Contractors_IssuerContractorId",
                        column: x => x.IssuerContractorId,
                        principalTable: "Contractors",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SimplifiedPayments",
                columns: table => new
                {
                    ID = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SaleId = table.Column<int>(type: "integer", nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsReversed = table.Column<bool>(type: "boolean", nullable: false),
                    ReversedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReversalReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SimplifiedPayments", x => x.ID);
                    table.CheckConstraint("CK_SimplifiedPayments_DateRange", "\"PaymentDate\" >= DATE '2000-01-01' AND \"PaymentDate\" <= DATE '2100-12-31'");
                    table.CheckConstraint("CK_SimplifiedPayments_PositiveAmount", "\"Amount\" > 0");
                    table.ForeignKey(
                        name: "FK_SimplifiedPayments_SimplifiedSales_SaleId",
                        column: x => x.SaleId,
                        principalTable: "SimplifiedSales",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SimplifiedSaleAuditEntries",
                columns: table => new
                {
                    ID = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SaleId = table.Column<int>(type: "integer", nullable: false),
                    EventType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Details = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SimplifiedSaleAuditEntries", x => x.ID);
                    table.ForeignKey(
                        name: "FK_SimplifiedSaleAuditEntries_SimplifiedSales_SaleId",
                        column: x => x.SaleId,
                        principalTable: "SimplifiedSales",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "QuarterlyRevenueLimits",
                columns: new[] { "Year", "Amount", "Source", "UpdatedAt" },
                values: new object[,]
                {
                    { 2026, 10813.50m, "225% × PLN 4,806 — https://biznes.gov.pl/pl/portal/00115", new DateTime(2026, 12, 31, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { 2027, 11137.50m, "225% × PLN 4,950 — https://www.gov.pl/web/rodzina/minimalne-wynagrodzenie-za-prace", new DateTime(2026, 12, 31, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.CreateIndex(
                name: "IX_SimplifiedPayments_SaleId_PaymentDate",
                table: "SimplifiedPayments",
                columns: new[] { "SaleId", "PaymentDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SimplifiedSaleAuditEntries_SaleId_OccurredAt",
                table: "SimplifiedSaleAuditEntries",
                columns: new[] { "SaleId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SimplifiedSales_BuyerClientId_SaleDate",
                table: "SimplifiedSales",
                columns: new[] { "BuyerClientId", "SaleDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SimplifiedSales_IssuerContractorId_SaleDate",
                table: "SimplifiedSales",
                columns: new[] { "IssuerContractorId", "SaleDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SimplifiedSales_SaleDate",
                table: "SimplifiedSales",
                column: "SaleDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuarterlyRevenueLimits");

            migrationBuilder.DropTable(
                name: "SimplifiedPayments");

            migrationBuilder.DropTable(
                name: "SimplifiedSaleAuditEntries");

            migrationBuilder.DropTable(
                name: "SimplifiedSales");
        }
    }
}
