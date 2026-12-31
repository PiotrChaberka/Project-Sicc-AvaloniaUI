using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Project_SICC.Data;

public sealed record LedgerSnapshot(LedgerSaleRow[] Sales,LedgerPartyOption[] Issuers,LedgerPartyOption[] Buyers,
    LedgerPartyOption[] ReportIssuers,QuarterlyRevenueLimit[] Limits, LedgerAuditRow[] AuditEntries);

internal sealed class SimplifiedLedgerService
{
    private readonly Func<AppDbContext> _context;
    public SimplifiedLedgerService(Func<AppDbContext>? context=null) => _context=context??(()=>new AppDbContext());

    public async Task<LedgerSnapshot> LoadAsync(CancellationToken ct)
    {
        await using var db=_context();
        var sales=await db.Set<SimplifiedSale>().AsNoTracking().Include(s=>s.Payments).OrderBy(s=>s.SaleDate).ThenBy(s=>s.ID).ToListAsync(ct);
        var issuers=await db.Contractors.AsNoTracking().Where(c=>c.IsIssuer).OrderBy(c=>c.Company).ThenBy(c=>c.Name)
            .Select(c=>new LedgerPartyOption(c.ID,c.Company+" ("+c.Name+")")).ToArrayAsync(ct);
        var buyers=await db.Clients.AsNoTracking().OrderBy(c=>c.CompanyName).ThenBy(c=>c.Surname)
            .Select(c=>new LedgerPartyOption(c.Id,c.IsBusiness?(c.CompanyName??""):(c.Name+" "+c.Surname))).ToArrayAsync(ct);
        var limits=await db.Set<QuarterlyRevenueLimit>().AsNoTracking().OrderBy(l=>l.Year).ToArrayAsync(ct);
        var rows=sales.Select(s=>new LedgerSaleRow(s.ID,s.IssuerContractorId,s.BuyerClientId,s.IssuerName,s.BuyerName,s.SaleDate,
            s.AmountDue,s.Description,s.DocumentReference,s.IsVoided,
            s.Payments.OrderByDescending(p=>p.PaymentDate).ThenByDescending(p=>p.ID)
                .Select(p=>new LedgerPaymentRow(p.ID,p.PaymentDate,p.Amount,p.Note,p.IsReversed)).ToArray())).ToArray();
        // Keep historical issuers available as report filters after unmarking their role.
        var report=issuers.Concat(rows.GroupBy(r=>r.IssuerContractorId).Select(g=>new LedgerPartyOption(g.Key,g.First().IssuerName)))
            .GroupBy(o=>o.ID).Select(g=>g.First()).OrderBy(o=>o.Label,StringComparer.CurrentCultureIgnoreCase).ToArray();
        var audit=await db.Set<SimplifiedSaleAudit>().AsNoTracking().OrderByDescending(a=>a.OccurredAt).ThenByDescending(a=>a.ID)
            .Select(a=>new LedgerAuditRow(a.SaleId,a.OccurredAt,a.EventType,a.Details,a.Reason)).ToArrayAsync(ct);
        return new LedgerSnapshot(rows,issuers,buyers,report,limits,audit);
    }

    private static void ValidateDate(DateOnly date,string label)
    {
        if(!LedgerRules.ValidYear(date.Year)) throw new CatalogValidationException($"{label} must be between 2000 and 2100.");
    }
    private static string? Optional(string? input,int length,string label)
    {
        var trimmed=input?.Trim();
        if(trimmed?.Length>length) throw new CatalogValidationException($"{label} is too long (maximum {length} characters).");
        return string.IsNullOrEmpty(trimmed)?null:trimmed;
    }
    private static string IssuerLabel(Contractor c) => string.IsNullOrWhiteSpace(c.Company)?c.Name:c.Company;
    private static string BuyerLabel(Client c) => c.IsBusiness?(c.CompanyName??""):$"{c.Name} {c.Surname}".Trim();
    private static string Describe(SimplifiedSale s) =>
        FormattableString.Invariant($"Issuer #{s.IssuerContractorId}; buyer #{s.BuyerClientId}; date {s.SaleDate:yyyy-MM-dd}; due {s.AmountDue:0.00} PLN.");
    private static SimplifiedSaleAudit Audit(int saleId,string type,string details,string? reason=null) => new()
    {SaleId=saleId,EventType=type,Details=details,Reason=reason,OccurredAt=DateTime.UtcNow};

    public async Task<int> SaveSaleAsync(int? id,int issuerId,int buyerId,DateOnly date,decimal due,string? description,
        string? reference,string? correctionReason,CancellationToken ct)
    {
        ValidateDate(date,"Sale date");
        CatalogRules.ValidateMoney(due,"Amount due");
        if(due<=0) throw new CatalogValidationException("Amount due must be greater than zero.");
        description=CatalogRules.Required(description,"a sales description",500);reference=Optional(reference,120,"Document reference");
        if(issuerId<=0||buyerId<=0)throw new CatalogValidationException("Select an issuer Contractor and a buyer Client.");
        await using var db=_context();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(reference is not null)
        {
            string key=reference.ToLowerInvariant();
            var start=new DateOnly(date.Year,1,1);var end=new DateOnly(date.Year,12,31);
            if(await db.Set<SimplifiedSale>().AnyAsync(s=>s.ID!=id.GetValueOrDefault()&&s.IssuerContractorId==issuerId&&
                !s.IsVoided&&s.SaleDate>=start&&s.SaleDate<=end&&s.DocumentReference!=null&&s.DocumentReference.ToLower()==key,ct))
                throw new CatalogValidationException("This issuer already has a sale with that document reference in this year.");
        }
        SimplifiedSale item;
        if(id.HasValue)
        {
            item=await db.Set<SimplifiedSale>().Include(s=>s.Payments).SingleOrDefaultAsync(s=>s.ID==id,ct)
                ??throw new CatalogValidationException("Sale no longer exists. Refresh the ledger.");
            if(item.IsVoided)throw new CatalogValidationException("Voided sales cannot be edited.");
            if(due<item.Payments.Where(p=>!p.IsReversed).Sum(p=>p.Amount))
                throw new CatalogValidationException("Amount due cannot be below recorded payments. Correct payments first.");
            string old=Describe(item);
            bool partyChanged=item.IssuerContractorId!=issuerId||item.BuyerClientId!=buyerId;
            bool textChanged=item.Description!=description||item.DocumentReference!=reference;
            if(!partyChanged&&!textChanged&&item.SaleDate==date&&item.AmountDue==due)return item.ID;
            var reason=CatalogRules.Required(correctionReason,"a correction reason",300);
            if(item.IssuerContractorId!=issuerId)
            {
                var issuer=await db.Contractors.AsNoTracking().SingleOrDefaultAsync(c=>c.ID==issuerId&&c.IsIssuer,ct)
                    ??throw new CatalogValidationException("Issuer must be a designated own Contractor profile.");
                item.IssuerContractorId=issuer.ID;item.IssuerName=IssuerLabel(issuer);item.IssuerTaxIdentifier=issuer.TaxIdentifier;
            }
            if(item.BuyerClientId!=buyerId)
            {
                var buyer=await db.Clients.AsNoTracking().SingleOrDefaultAsync(c=>c.Id==buyerId,ct)
                    ??throw new CatalogValidationException("Buyer Client no longer exists.");
                item.BuyerClientId=buyer.Id;item.BuyerName=BuyerLabel(buyer);item.BuyerTaxIdentifier=buyer.IsBusiness?buyer.TaxIdentifier:null;
            }
            item.SaleDate=date;item.AmountDue=due;item.Description=description;item.DocumentReference=reference;item.UpdatedAt=DateTime.UtcNow;
            db.Set<SimplifiedSaleAudit>().Add(Audit(item.ID,"Corrected",old+" → "+Describe(item)+(textChanged?" Description/reference changed.":""),reason));
        }
        else
        {
            var issuer=await db.Contractors.AsNoTracking().SingleOrDefaultAsync(c=>c.ID==issuerId&&c.IsIssuer,ct)
                ??throw new CatalogValidationException("Issuer must be a designated own Contractor profile.");
            var buyer=await db.Clients.AsNoTracking().SingleOrDefaultAsync(c=>c.Id==buyerId,ct)
                ??throw new CatalogValidationException("Buyer Client no longer exists.");
            item=new SimplifiedSale{IssuerContractorId=issuer.ID,BuyerClientId=buyer.Id,IssuerName=IssuerLabel(issuer),
                BuyerName=BuyerLabel(buyer),IssuerTaxIdentifier=issuer.TaxIdentifier,BuyerTaxIdentifier=buyer.IsBusiness?buyer.TaxIdentifier:null,
                SaleDate=date,AmountDue=due,Description=description,DocumentReference=reference,CreatedAt=DateTime.UtcNow,UpdatedAt=DateTime.UtcNow};
            db.Set<SimplifiedSale>().Add(item);
            await db.SaveChangesAsync(ct);
            db.Set<SimplifiedSaleAudit>().Add(Audit(item.ID,"Created",Describe(item)));
        }
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return item.ID;
    }

    public async Task AddPaymentAsync(int saleId,DateOnly date,decimal amount,string? note,CancellationToken ct)
    {
        ValidateDate(date,"Payment date");CatalogRules.ValidateMoney(amount,"Payment");
        if(amount<=0)throw new CatalogValidationException("Payment must be greater than zero.");
        note=Optional(note,300,"Payment note");
        await using var db=_context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var sale=await db.Set<SimplifiedSale>().Include(s=>s.Payments).SingleOrDefaultAsync(s=>s.ID==saleId,ct)
            ??throw new CatalogValidationException("Sale no longer exists.");
        if(sale.IsVoided)throw new CatalogValidationException("A voided sale cannot receive payments.");
        decimal received=sale.Payments.Where(p=>!p.IsReversed).Sum(p=>p.Amount);
        if(amount>sale.AmountDue-received)throw new CatalogValidationException("Payment exceeds the outstanding amount.");
        var payment=new SimplifiedPayment{SaleId=sale.ID,PaymentDate=date,Amount=amount,Note=note,CreatedAt=DateTime.UtcNow};
        db.Set<SimplifiedPayment>().Add(payment);sale.UpdatedAt=DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        db.Set<SimplifiedSaleAudit>().Add(Audit(sale.ID,"Payment recorded",FormattableString.Invariant($"Payment #{payment.ID}: {amount:0.00} PLN, {date:yyyy-MM-dd}.")));
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }

    public async Task ReversePaymentAsync(int saleId,int paymentId,string? reason,CancellationToken ct)
    {
        reason=CatalogRules.Required(reason,"a payment reversal reason",300);
        await using var db=_context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var payment=await db.Set<SimplifiedPayment>().Include(p=>p.Sale).SingleOrDefaultAsync(p=>p.ID==paymentId&&p.SaleId==saleId,ct)
            ??throw new CatalogValidationException("Payment no longer exists.");
        if(payment.IsReversed)throw new CatalogValidationException("Payment has already been reversed.");
        payment.IsReversed=true;payment.ReversedAt=DateTime.UtcNow;payment.ReversalReason=reason;payment.Sale.UpdatedAt=DateTime.UtcNow;
        db.Set<SimplifiedSaleAudit>().Add(Audit(saleId,"Payment reversed",FormattableString.Invariant($"Payment #{payment.ID}: {payment.Amount:0.00} PLN."),reason));
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }

    public async Task VoidSaleAsync(int saleId,string? reason,CancellationToken ct)
    {
        reason=CatalogRules.Required(reason,"a void reason",300);
        await using var db=_context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var sale=await db.Set<SimplifiedSale>().Include(s=>s.Payments).SingleOrDefaultAsync(s=>s.ID==saleId,ct)
            ??throw new CatalogValidationException("Sale no longer exists.");
        if(sale.IsVoided)throw new CatalogValidationException("Sale is already voided.");
        if(sale.Payments.Any(p=>!p.IsReversed))throw new CatalogValidationException("Reverse incorrect payment records before voiding this sale.");
        sale.IsVoided=true;sale.VoidedAt=DateTime.UtcNow;sale.VoidReason=reason;sale.UpdatedAt=DateTime.UtcNow;
        db.Set<SimplifiedSaleAudit>().Add(Audit(saleId,"Voided",Describe(sale),reason));
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }

    public async Task SaveLimitAsync(int year,decimal limit,string? source,CancellationToken ct)
    {
        if(!LedgerRules.ValidYear(year))throw new CatalogValidationException("Choose a year between 2000 and 2100.");
        CatalogRules.ValidateMoney(limit,"Quarterly reference limit");
        if(limit<=0)throw new CatalogValidationException("Quarterly reference limit must be positive.");
        source=CatalogRules.Required(source,"a limit source or explanation",500);
        await using var db=_context();
        var item=await db.Set<QuarterlyRevenueLimit>().FindAsync(new object[]{year},ct);
        if(item is null){item=new QuarterlyRevenueLimit{Year=year};db.Add(item);}
        item.Amount=limit;item.Source=source;item.UpdatedAt=DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
