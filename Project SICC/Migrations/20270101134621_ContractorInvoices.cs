using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Project_SICC.Migrations
{
    /// <inheritdoc />
    public partial class ContractorInvoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Invoices",
                columns: table => new
                {
                    ID = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IssuerContractorId = table.Column<int>(type: "integer", nullable: false),
                    ContractId = table.Column<int>(type: "integer", nullable: false),
                    BuyerClientId = table.Column<int>(type: "integer", nullable: false),
                    LegacySaleId = table.Column<int>(type: "integer", nullable: true),
                    SellerName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SellerAddress = table.Column<string>(type: "character varying(700)", maxLength: 700, nullable: false),
                    SellerTaxIdentifier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    BuyerName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    BuyerAddress = table.Column<string>(type: "character varying(700)", maxLength: 700, nullable: false),
                    BuyerTaxIdentifier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ContractNumber = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    SaleDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IssueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PaymentDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    InvoiceNumber = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    NumberKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IssueChannel = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    KsefReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TotalNet = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalVat = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalGross = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VoidedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VoidReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoices", x => x.ID);
                    table.CheckConstraint("CK_Invoices_RecordedNumber", "\"Status\" = 'Draft' OR \"NumberKey\" IS NOT NULL");
                    table.CheckConstraint("CK_Invoices_Status", "\"Status\" IN ('Draft','Recorded','Voided')");
                    table.CheckConstraint("CK_Invoices_Totals", "\"TotalNet\" >= 0 AND \"TotalVat\" >= 0 AND \"TotalGross\" > 0 AND \"TotalGross\" = \"TotalNet\" + \"TotalVat\"");
                    table.ForeignKey(
                        name: "FK_Invoices_Clients_BuyerClientId",
                        column: x => x.BuyerClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invoices_Contractors_IssuerContractorId",
                        column: x => x.IssuerContractorId,
                        principalTable: "Contractors",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invoices_Contracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "Contracts",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invoices_SimplifiedSales_LegacySaleId",
                        column: x => x.LegacySaleId,
                        principalTable: "SimplifiedSales",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceLines",
                columns: table => new
                {
                    ID = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InvoiceId = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Unit = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitNet = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    VatCode = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    Net = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Vat = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Gross = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceLines", x => x.ID);
                    table.CheckConstraint("CK_InvoiceLines_Quantity", "\"Quantity\" > 0 AND \"UnitNet\" >= 0");
                    table.CheckConstraint("CK_InvoiceLines_Totals", "\"Net\" >= 0 AND \"Vat\" >= 0 AND \"Gross\" = \"Net\" + \"Vat\"");
                    table.CheckConstraint("CK_InvoiceLines_VatCode", "\"VatCode\" IN ('zw','0','5','8','23')");
                    table.ForeignKey(
                        name: "FK_InvoiceLines_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "Invoices",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_InvoiceId_Position",
                table: "InvoiceLines",
                columns: new[] { "InvoiceId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_ProductId",
                table: "InvoiceLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_BuyerClientId_SaleDate",
                table: "Invoices",
                columns: new[] { "BuyerClientId", "SaleDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_ContractId",
                table: "Invoices",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_IssuerContractorId_NumberKey",
                table: "Invoices",
                columns: new[] { "IssuerContractorId", "NumberKey" },
                unique: true,
                filter: "\"NumberKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_IssuerContractorId_SaleDate",
                table: "Invoices",
                columns: new[] { "IssuerContractorId", "SaleDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_KsefReference",
                table: "Invoices",
                column: "KsefReference",
                unique: true,
                filter: "\"KsefReference\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_LegacySaleId",
                table: "Invoices",
                column: "LegacySaleId",
                unique: true,
                filter: "\"LegacySaleId\" IS NOT NULL AND \"Status\" <> 'Voided'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoiceLines");

            migrationBuilder.DropTable(
                name: "Invoices");
        }
    }
}
