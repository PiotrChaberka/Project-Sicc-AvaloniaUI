using System;
using System.Collections.Generic;

namespace Project_SICC.Data;

// One invoice header owns all sale lines. Reports aggregate headers once,
// never one independently maintained sales row per invoice or product.
public sealed class Invoice
{
    public int ID { get; set; }
    public int IssuerContractorId { get; set; }
    public int ContractId { get; set; }
    public int BuyerClientId { get; set; }
    public int? LegacySaleId { get; set; }
    public Contractor Issuer { get; set; } = null!;
    public Contract Contract { get; set; } = null!;
    public Client Buyer { get; set; } = null!;
    public SimplifiedSale? LegacySale { get; set; }
    public string SellerName { get; set; } = "";
    public string SellerAddress { get; set; } = "";
    public string? SellerTaxIdentifier { get; set; }
    public string BuyerName { get; set; } = "";
    public string BuyerAddress { get; set; } = "";
    public string? BuyerTaxIdentifier { get; set; }
    public string ContractNumber { get; set; } = "";
    public DateOnly SaleDate { get; set; }
    public DateOnly IssueDate { get; set; }
    public DateOnly? PaymentDueDate { get; set; }
    public string? InvoiceNumber { get; set; }
    public string? NumberKey { get; set; }
    public string Status { get; set; } = InvoiceRules.Draft;
    public string? IssueChannel { get; set; }
    public string? KsefReference { get; set; }
    public string? Notes { get; set; }
    public decimal TotalNet { get; set; }
    public decimal TotalVat { get; set; }
    public decimal TotalGross { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? RecordedAt { get; set; }
    public DateTime? VoidedAt { get; set; }
    public string? VoidReason { get; set; }
    public List<InvoiceLine> Lines { get; set; } = new();
}

public sealed class InvoiceLine
{
    public int ID { get; set; }
    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int Position { get; set; }
    public string Description { get; set; } = "";
    public string Unit { get; set; } = "szt.";
    public decimal Quantity { get; set; }
    public decimal UnitNet { get; set; }
    public string VatCode { get; set; } = "zw";
    public decimal Net { get; set; }
    public decimal Vat { get; set; }
    public decimal Gross { get; set; }
}
