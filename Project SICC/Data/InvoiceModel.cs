using Microsoft.EntityFrameworkCore;

namespace Project_SICC.Data;

internal static class InvoiceModel
{
    internal static void Configure(ModelBuilder model)
    {
        model.Entity<Invoice>(e=>
        {
            e.ToTable("Invoices",t=>
            {
                t.HasCheckConstraint("CK_Invoices_Status","\"Status\" IN ('Draft','Recorded','Voided')");
                t.HasCheckConstraint("CK_Invoices_Totals","\"TotalNet\" >= 0 AND \"TotalVat\" >= 0 AND \"TotalGross\" > 0 AND \"TotalGross\" = \"TotalNet\" + \"TotalVat\"");
                t.HasCheckConstraint("CK_Invoices_RecordedNumber","\"Status\" = 'Draft' OR \"NumberKey\" IS NOT NULL");
            });
            e.Property(x=>x.TotalNet).HasPrecision(18,2);e.Property(x=>x.TotalVat).HasPrecision(18,2);e.Property(x=>x.TotalGross).HasPrecision(18,2);
            e.Property(x=>x.SellerName).HasMaxLength(300);e.Property(x=>x.BuyerName).HasMaxLength(300);
            e.Property(x=>x.SellerAddress).HasMaxLength(700);e.Property(x=>x.BuyerAddress).HasMaxLength(700);
            e.Property(x=>x.SellerTaxIdentifier).HasMaxLength(100);e.Property(x=>x.BuyerTaxIdentifier).HasMaxLength(100);
            e.Property(x=>x.ContractNumber).HasMaxLength(120);e.Property(x=>x.InvoiceNumber).HasMaxLength(120);
            e.Property(x=>x.NumberKey).HasMaxLength(120);e.Property(x=>x.Status).HasMaxLength(20);e.Property(x=>x.IssueChannel).HasMaxLength(40);
            e.Property(x=>x.KsefReference).HasMaxLength(120);e.Property(x=>x.Notes).HasMaxLength(1000);e.Property(x=>x.VoidReason).HasMaxLength(300);
            e.HasIndex(x=>new{x.IssuerContractorId,x.SaleDate});e.HasIndex(x=>new{x.BuyerClientId,x.SaleDate});e.HasIndex(x=>x.ContractId);
            e.HasIndex(x=>new{x.IssuerContractorId,x.NumberKey}).IsUnique().HasFilter("\"NumberKey\" IS NOT NULL");
            e.HasIndex(x=>x.KsefReference).IsUnique().HasFilter("\"KsefReference\" IS NOT NULL");
            e.HasIndex(x=>x.LegacySaleId).IsUnique().HasFilter("\"LegacySaleId\" IS NOT NULL AND \"Status\" <> 'Voided'");
            e.HasOne(x=>x.Issuer).WithMany().HasForeignKey(x=>x.IssuerContractorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x=>x.Contract).WithMany().HasForeignKey(x=>x.ContractId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x=>x.Buyer).WithMany().HasForeignKey(x=>x.BuyerClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x=>x.LegacySale).WithMany().HasForeignKey(x=>x.LegacySaleId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<InvoiceLine>(e=>
        {
            e.ToTable("InvoiceLines",t=>
            {
                t.HasCheckConstraint("CK_InvoiceLines_Quantity","\"Quantity\" > 0 AND \"UnitNet\" >= 0");
                t.HasCheckConstraint("CK_InvoiceLines_Totals","\"Net\" >= 0 AND \"Vat\" >= 0 AND \"Gross\" = \"Net\" + \"Vat\"");
                t.HasCheckConstraint("CK_InvoiceLines_VatCode","\"VatCode\" IN ('zw','0','5','8','23')");
            });
            e.Property(x=>x.Quantity).HasPrecision(18,4);e.Property(x=>x.UnitNet).HasPrecision(18,2);
            e.Property(x=>x.Net).HasPrecision(18,2);e.Property(x=>x.Vat).HasPrecision(18,2);e.Property(x=>x.Gross).HasPrecision(18,2);
            e.Property(x=>x.Description).HasMaxLength(300);e.Property(x=>x.Unit).HasMaxLength(30);e.Property(x=>x.VatCode).HasMaxLength(5);
            e.HasIndex(x=>new{x.InvoiceId,x.Position}).IsUnique();
            e.HasOne(x=>x.Invoice).WithMany(x=>x.Lines).HasForeignKey(x=>x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x=>x.Product).WithMany().HasForeignKey(x=>x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
