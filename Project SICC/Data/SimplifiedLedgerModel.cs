using System;
using Microsoft.EntityFrameworkCore;

namespace Project_SICC.Data;

internal static class SimplifiedLedgerModel
{
    internal static void Configure(ModelBuilder model)
    {
        model.Entity<SimplifiedSale>(e=>
        {
            e.ToTable("SimplifiedSales",t=>
            {
                t.HasCheckConstraint("CK_SimplifiedSales_PositiveDue","\"AmountDue\" > 0");
                t.HasCheckConstraint("CK_SimplifiedSales_DateRange","\"SaleDate\" >= DATE '2000-01-01' AND \"SaleDate\" <= DATE '2100-12-31'");
            });
            e.Property(x=>x.AmountDue).HasPrecision(18,2);
            e.Property(x=>x.IssuerName).HasMaxLength(300);e.Property(x=>x.BuyerName).HasMaxLength(300);
            e.Property(x=>x.IssuerTaxIdentifier).HasMaxLength(100);e.Property(x=>x.BuyerTaxIdentifier).HasMaxLength(100);
            e.Property(x=>x.Description).HasMaxLength(500);e.Property(x=>x.DocumentReference).HasMaxLength(120);e.Property(x=>x.VoidReason).HasMaxLength(300);
            e.HasIndex(x=>new{x.IssuerContractorId,x.SaleDate});e.HasIndex(x=>new{x.BuyerClientId,x.SaleDate});e.HasIndex(x=>x.SaleDate);
            e.HasOne(x=>x.Issuer).WithMany().HasForeignKey(x=>x.IssuerContractorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x=>x.Buyer).WithMany().HasForeignKey(x=>x.BuyerClientId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<SimplifiedPayment>(e=>
        {
            e.ToTable("SimplifiedPayments",t=>
            {
                t.HasCheckConstraint("CK_SimplifiedPayments_PositiveAmount","\"Amount\" > 0");
                t.HasCheckConstraint("CK_SimplifiedPayments_DateRange","\"PaymentDate\" >= DATE '2000-01-01' AND \"PaymentDate\" <= DATE '2100-12-31'");
            });
            e.Property(x=>x.Amount).HasPrecision(18,2);e.Property(x=>x.Note).HasMaxLength(300);e.Property(x=>x.ReversalReason).HasMaxLength(300);
            e.HasIndex(x=>new{x.SaleId,x.PaymentDate});
            e.HasOne(x=>x.Sale).WithMany(s=>s.Payments).HasForeignKey(x=>x.SaleId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<SimplifiedSaleAudit>(e=>
        {
            e.ToTable("SimplifiedSaleAuditEntries");
            e.Property(x=>x.EventType).HasMaxLength(50);e.Property(x=>x.Details).HasMaxLength(1000);e.Property(x=>x.Reason).HasMaxLength(300);
            e.HasIndex(x=>new{x.SaleId,x.OccurredAt});
            e.HasOne(x=>x.Sale).WithMany().HasForeignKey(x=>x.SaleId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<QuarterlyRevenueLimit>(e=>
        {
            e.ToTable("QuarterlyRevenueLimits",t=>
            {
                t.HasCheckConstraint("CK_QuarterlyRevenueLimits_Positive","\"Amount\" > 0");
                t.HasCheckConstraint("CK_QuarterlyRevenueLimits_Year","\"Year\" BETWEEN 2000 AND 2100");
            });
            e.HasKey(x=>x.Year); e.Property(x=>x.Year).ValueGeneratedNever();e.Property(x=>x.Amount).HasPrecision(18,2);
            e.Property(x=>x.Source).HasMaxLength(500);
            e.HasData(new QuarterlyRevenueLimit{Year=2026,Amount=10813.50m,Source="225% × PLN 4,806 — https://biznes.gov.pl/pl/portal/00115",
                UpdatedAt=new DateTime(2026,12,31,0,0,0,DateTimeKind.Utc)},
                new QuarterlyRevenueLimit{Year=2027,Amount=11137.50m,Source="225% × PLN 4,950 — https://www.gov.pl/web/rodzina/minimalne-wynagrodzenie-za-prace",
                UpdatedAt=new DateTime(2026,12,31,0,0,0,DateTimeKind.Utc)});
        });
    }
}