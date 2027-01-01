using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Project_SICC.Data;

public sealed record InvoiceWorkspace(InvoiceRow[] Invoices,InvoiceParty[] Issuers,InvoiceParty[] Buyers,
    InvoiceContractOption[] Contracts,InvoiceProductOption[] Products,LegacySaleOption[] LegacySales);

internal sealed class InvoiceService
{
    private readonly Func<AppDbContext> _context;
    public InvoiceService(Func<AppDbContext>? context=null)=>_context=context??(()=>new AppDbContext());

    internal static InvoiceRow ToRow(Invoice x)=>new(x.ID,x.IssuerContractorId,x.ContractId,x.BuyerClientId,x.LegacySaleId,
        x.SellerName,x.SellerAddress,x.SellerTaxIdentifier,x.BuyerName,x.BuyerAddress,x.BuyerTaxIdentifier,x.ContractNumber,
        x.SaleDate,x.IssueDate,x.PaymentDueDate,x.InvoiceNumber,x.Status,x.IssueChannel,x.KsefReference,x.Notes,
        x.TotalNet,x.TotalVat,x.TotalGross,x.VoidReason,
        x.Lines.OrderBy(l=>l.Position).Select(l=>new InvoiceLineRow(l.ID,l.ProductId,l.Position,l.Description,l.Unit,l.Quantity,l.UnitNet,l.VatCode,l.Net,l.Vat,l.Gross)).ToArray());

    public async Task<InvoiceWorkspace> LoadAsync(CancellationToken ct)
    {
        await using var db=_context();
        var invoices=await db.Set<Invoice>().AsNoTracking().Include(x=>x.Lines).OrderByDescending(x=>x.SaleDate).ThenByDescending(x=>x.ID).ToListAsync(ct);
        var issuers=await db.Contractors.AsNoTracking().Where(x=>x.IsIssuer).OrderBy(x=>x.Company).ThenBy(x=>x.Name)
            .Select(x=>new InvoiceParty(x.ID,x.Company+" ("+x.Name+")")).ToArrayAsync(ct);
        var buyers=await db.Clients.AsNoTracking().OrderBy(x=>x.CompanyName).ThenBy(x=>x.Surname)
            .Select(x=>new InvoiceParty(x.Id,x.IsBusiness?(x.CompanyName??""):(x.Name+" "+x.Surname))).ToArrayAsync(ct);
        var contracts=(await db.Contracts.AsNoTracking().OrderBy(x=>x.ContractNumber).Select(x=>new {x.ID,x.ContractorID,x.ContractNumber,x.StartDate,x.EndDate,x.IsActive}).ToListAsync(ct))
            .Select(x=>new InvoiceContractOption(x.ID,x.ContractorID,x.ContractNumber,DateOnly.FromDateTime(x.StartDate),DateOnly.FromDateTime(x.EndDate),x.IsActive)).ToArray();
        var products=await db.Products.AsNoTracking().OrderBy(x=>x.ProductName).Select(x=>new InvoiceProductOption(x.ID,x.ProductName+" · "+x.Company,x.SuggestedPrice,x.ProductName)).ToArrayAsync(ct);
        var legacy=await db.SimplifiedSales.AsNoTracking().Where(x=>!x.IsVoided).OrderByDescending(x=>x.SaleDate)
            .Select(x=>new LegacySaleOption(x.ID,x.IssuerContractorId,x.BuyerClientId,x.SaleDate,x.AmountDue,x.Description,x.DocumentReference)).ToArrayAsync(ct);
        return new(invoices.Select(ToRow).ToArray(),issuers,buyers,contracts,products,legacy);
    }

    private static string SellerAddress(Contractor c)=>string.Join(", ",new[]{c.BillingAddress,
        string.Join(" ",new[]{c.PostalCode,c.City}.Where(x=>!string.IsNullOrWhiteSpace(x))),c.Country}.Where(s=>!string.IsNullOrWhiteSpace(s)));

    private static async Task<(Contractor Issuer, Contract Contract, Client Buyer)> ValidateParties(AppDbContext db,InvoiceDraftInput input,CancellationToken ct)
    {
        var issuer=await db.Contractors.AsNoTracking().SingleOrDefaultAsync(x=>x.ID==input.IssuerId&&x.IsIssuer,ct)
            ??throw new CatalogValidationException("Select a designated own Contractor as issuer.");
        var contract=await db.Contracts.AsNoTracking().SingleOrDefaultAsync(x=>x.ID==input.ContractId&&x.ContractorID==issuer.ID,ct)
            ??throw new CatalogValidationException("Select a contract belonging to the selected issuer.");
        if(!contract.IsActive||input.SaleDate<DateOnly.FromDateTime(contract.StartDate)||input.SaleDate>DateOnly.FromDateTime(contract.EndDate))
            throw new CatalogValidationException("The selected contract must be active on the sale date.");
        var buyer=await db.Clients.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==input.BuyerId,ct)
            ??throw new CatalogValidationException("Select an existing Client as buyer.");
        return(issuer,contract,buyer);
    }

    public async Task<int> SaveDraftAsync(int? id,InvoiceDraftInput input,CancellationToken ct)
    {
        InvoiceRules.ValidateDates(input.SaleDate,input.IssueDate,input.PaymentDueDate);
        var total=InvoiceRules.Total(input.Lines);
        var number=InvoiceRules.Optional(input.InvoiceNumber,120,"Proposed invoice number");
        var notes=InvoiceRules.Optional(input.Notes,1000,"Notes");
        await using var db=_context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var parties=await ValidateParties(db,input,ct);
        int[] productIds=input.Lines.Select(x=>x.ProductId).Distinct().ToArray();
        if(await db.Products.CountAsync(x=>productIds.Contains(x.ID),ct)!=productIds.Length)
            throw new CatalogValidationException("A selected product no longer exists.");
        if(input.LegacySaleId.HasValue)
        {
            var legacy=await db.SimplifiedSales.AsNoTracking().SingleOrDefaultAsync(s=>s.ID==input.LegacySaleId.Value&&!s.IsVoided,ct)
                ??throw new CatalogValidationException("Legacy sale is no longer available.");
            if(legacy.IssuerContractorId!=input.IssuerId||legacy.BuyerClientId!=input.BuyerId||legacy.SaleDate!=input.SaleDate||legacy.AmountDue!=total.Gross)
                throw new CatalogValidationException("Reconciled invoice must match legacy issuer, buyer, sale date and amount due exactly.");
            if(await db.Set<Invoice>().AnyAsync(x=>x.ID!=id.GetValueOrDefault()&&x.LegacySaleId==input.LegacySaleId&&x.Status!=InvoiceRules.Voided,ct))
                throw new CatalogValidationException("This legacy sale is already linked to an invoice.");
        }
        Invoice invoice;
        if(id.HasValue)
        {
            invoice=await db.Set<Invoice>().Include(x=>x.Lines).SingleOrDefaultAsync(x=>x.ID==id.Value,ct)
                ??throw new CatalogValidationException("Invoice no longer exists.");
            if(invoice.Status!=InvoiceRules.Draft)throw new CatalogValidationException("Only drafts may be edited.");
            db.Set<InvoiceLine>().RemoveRange(invoice.Lines);invoice.Lines.Clear();
            // Delete old draft lines before reusing their unique positions, within the same transaction.
            await db.SaveChangesAsync(ct);
        }
        else{invoice=new Invoice{CreatedAt=DateTime.UtcNow};db.Set<Invoice>().Add(invoice);}
        invoice.IssuerContractorId=parties.Issuer.ID;invoice.ContractId=parties.Contract.ID;invoice.BuyerClientId=parties.Buyer.Id;
        invoice.LegacySaleId=input.LegacySaleId;
        invoice.SellerName=string.IsNullOrWhiteSpace(parties.Issuer.Company)?parties.Issuer.Name:parties.Issuer.Company;
        invoice.SellerAddress=SellerAddress(parties.Issuer);invoice.SellerTaxIdentifier=parties.Issuer.TaxIdentifier;
        invoice.BuyerName=parties.Buyer.DisplayName;invoice.BuyerAddress=parties.Buyer.InvoiceAddress;
        invoice.BuyerTaxIdentifier=parties.Buyer.IsBusiness?parties.Buyer.TaxIdentifier:null;
        invoice.ContractNumber=parties.Contract.ContractNumber;invoice.SaleDate=input.SaleDate;invoice.IssueDate=input.IssueDate;
        invoice.PaymentDueDate=input.PaymentDueDate;invoice.InvoiceNumber=number;invoice.NumberKey=null;invoice.Notes=notes;
        invoice.TotalNet=total.Net;invoice.TotalVat=total.Vat;invoice.TotalGross=total.Gross;invoice.UpdatedAt=DateTime.UtcNow;
        foreach(var (line,index) in input.Lines.Select((line,index)=>(line,index)))
        {
            var a=InvoiceRules.Calculate(line);
            invoice.Lines.Add(new InvoiceLine{ProductId=line.ProductId,Position=index+1,Description=line.Description.Trim(),Unit=line.Unit.Trim(),
                Quantity=line.Quantity,UnitNet=line.UnitNet,VatCode=line.VatCode,Net=a.Net,Vat=a.Vat,Gross=a.Gross});
        }
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return invoice.ID;
    }

    public async Task RecordIssuedAsync(int id,string? number,string channel,string? ksefReference,bool confirmed,CancellationToken ct)
    {
        if(!confirmed)throw new CatalogValidationException("Confirm that the invoice has already been issued through the applicable channel.");
        number=CatalogRules.Required(number,"the actual issued invoice number",120);
        var reference=InvoiceRules.Optional(ksefReference,120,"KSeF reference");
        if(channel is not ("KSeF" or "Other permitted channel"))throw new CatalogValidationException("Select the actual issuing channel.");
        if(channel=="KSeF"&&string.IsNullOrWhiteSpace(reference))throw new CatalogValidationException("Enter the KSeF reference for a KSeF invoice.");
        if(channel!="KSeF")reference=null;
        await using var db=_context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var invoice=await db.Set<Invoice>().Include(x=>x.Lines).SingleOrDefaultAsync(x=>x.ID==id,ct)
            ??throw new CatalogValidationException("Invoice no longer exists.");
        if(invoice.Status!=InvoiceRules.Draft)throw new CatalogValidationException("Only a draft can be marked as an issued invoice record.");
        if(invoice.IssueDate>DateOnly.FromDateTime(DateTime.Today))throw new CatalogValidationException("An already-issued invoice cannot have a future issue date.");
        if(string.IsNullOrWhiteSpace(invoice.SellerName)||string.IsNullOrWhiteSpace(invoice.BuyerName)||
            string.IsNullOrWhiteSpace(invoice.SellerAddress)||string.IsNullOrWhiteSpace(invoice.BuyerAddress))
            throw new CatalogValidationException("Seller and buyer name/address are required. Complete the profiles, then resave this draft.");
        if(channel=="KSeF"&&string.IsNullOrWhiteSpace(invoice.SellerTaxIdentifier))
            throw new CatalogValidationException("The issuer tax identifier is required for a recorded KSeF invoice.");
        var key=number.ToUpperInvariant();
        if(await db.Set<Invoice>().AnyAsync(x=>x.ID!=id&&x.IssuerContractorId==invoice.IssuerContractorId&&x.NumberKey==key,ct))
            throw new CatalogValidationException("This invoice number is already recorded for the issuer.");
        if(reference is not null&&await db.Set<Invoice>().AnyAsync(x=>x.ID!=id&&x.KsefReference==reference,ct))
            throw new CatalogValidationException("This KSeF reference is already recorded.");
        invoice.InvoiceNumber=number;invoice.NumberKey=key;invoice.IssueChannel=channel;invoice.KsefReference=reference;
        invoice.Status=InvoiceRules.Recorded;invoice.RecordedAt=DateTime.UtcNow;invoice.UpdatedAt=DateTime.UtcNow;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }

    public async Task DeleteDraftAsync(int id,CancellationToken ct)
    {
        await using var db=_context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var invoice=await db.Set<Invoice>().Include(x=>x.Lines).SingleOrDefaultAsync(x=>x.ID==id,ct)
            ??throw new CatalogValidationException("Invoice no longer exists.");
        if(invoice.Status!=InvoiceRules.Draft)throw new CatalogValidationException("Issued invoice records cannot be deleted.");
        db.Set<InvoiceLine>().RemoveRange(invoice.Lines);db.Set<Invoice>().Remove(invoice);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task VoidRecordedAsync(int id,string? reason,bool confirmed,CancellationToken ct)
    {
        if(!confirmed)throw new CatalogValidationException("Confirm that this is a mistaken local record or that correction was handled externally.");
        reason=CatalogRules.Required(reason,"a correction/exclusion reason",300);
        await using var db=_context();
        var invoice=await db.Set<Invoice>().SingleOrDefaultAsync(x=>x.ID==id,ct)
            ??throw new CatalogValidationException("Invoice no longer exists.");
        if(invoice.Status!=InvoiceRules.Recorded)throw new CatalogValidationException("Only a recorded invoice can be excluded.");
        invoice.Status=InvoiceRules.Voided;invoice.VoidedAt=DateTime.UtcNow;invoice.VoidReason=reason;invoice.UpdatedAt=DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
