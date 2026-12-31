using System;
using System.Collections.Generic;

namespace Project_SICC.Data;

// A separate sales register: profile Revenue fields and supplier purchases are
// deliberately not used to compute the operator's income.
public sealed class SimplifiedSale
{
    public int ID { get; set; }
    public int IssuerContractorId { get; set; }
    public int BuyerClientId { get; set; }
    public Contractor Issuer { get; set; } = null!;
    public Client Buyer { get; set; } = null!;
    public string IssuerName { get; set; } = "";
    public string BuyerName { get; set; } = "";
    public string? IssuerTaxIdentifier { get; set; }
    public string? BuyerTaxIdentifier { get; set; }
    public DateOnly SaleDate { get; set; }
    public decimal AmountDue { get; set; }
    public string Description { get; set; } = "";
    public string? DocumentReference { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool IsVoided { get; set; }
    public DateTime? VoidedAt { get; set; }
    public string? VoidReason { get; set; }
    public List<SimplifiedPayment> Payments { get; set; } = new();
}

public sealed class SimplifiedPayment
{
    public int ID { get; set; }
    public int SaleId { get; set; }
    public SimplifiedSale Sale { get; set; } = null!;
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsReversed { get; set; }
    public DateTime? ReversedAt { get; set; }
    public string? ReversalReason { get; set; }
}

// The ledger keeps a non-destructive history of changes to dates, amounts and
// references, including corrections and reversals. No customer PII is copied here.
public sealed class SimplifiedSaleAudit
{
    public int ID { get; set; }
    public int SaleId { get; set; }
    public SimplifiedSale Sale { get; set; } = null!;
    public string EventType { get; set; } = "";
    public string Details { get; set; } = "";
    public string? Reason { get; set; }
    public DateTime OccurredAt { get; set; }
}

public sealed class QuarterlyRevenueLimit
{
    public int Year { get; set; }
    public decimal Amount { get; set; }
    public string Source { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
}
