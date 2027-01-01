using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using static Project_SICC.ViewModels.SpreadsheetExportViewModel;

namespace Project_SICC.Data;

public sealed record ReportIssuer(int ID,string Label,string? LimitsJson)
{
    public override string ToString()=>ID==0?Label:$"#{ID} · {Label}";
}
public sealed record InvoiceSalesRow(int ID,int IssuerId,string Issuer,int BuyerId,string Buyer,string ContractNumber,string InvoiceNumber,
    DateOnly SaleDate,DateOnly IssueDate,decimal TotalNet,decimal TotalVat,decimal Gross,int LineCount,int? LegacySaleId)
{
    public int Quarter=>LedgerRules.QuarterOf(SaleDate);
    public string SaleDateText=>SaleDate.ToString("yyyy-MM-dd");
    public string GrossText=>LedgerRules.Pln(Gross);
}
public sealed record LegacyArchiveRow(int ID,string Issuer,string Buyer,DateOnly SaleDate,decimal AmountDue,string Description,bool IsVoided,bool Reconciled)
{
    public string DateText=>SaleDate.ToString("yyyy-MM-dd");
    public string DueText=>LedgerRules.Pln(AmountDue);
    public string Status=>IsVoided?"Voided":Reconciled?"Linked to invoice":"Unreconciled";
}
public sealed record InvoiceReportSnapshot(InvoiceSalesRow[] Sales,ReportIssuer[] Issuers,LegacyArchiveRow[] Legacy);

public sealed record InvoiceQuarter(int Quarter,decimal SelectedGross,decimal OperatorGross,int Count,decimal? IssuerLimit,
    DateOnly? ExceededOn,decimal? OperatorReference,DateOnly? OperatorExceededOn)
{
    public string Title=>$"Q{Quarter}";
    public string TotalText=>LedgerRules.Pln(SelectedGross);
    public string CountText=>$"{Count} recorded invoice(s)";
    public bool Exceeded=>IssuerLimit.HasValue&&SelectedGross>IssuerLimit.Value;
    public bool HasLimit=>IssuerLimit.HasValue;
    public double Percent=>IssuerLimit is >0?Math.Min(100,(double)(SelectedGross/IssuerLimit.Value*100m)):0;
    public string LimitText=>IssuerLimit.HasValue?$"Issuer limit: {LedgerRules.Pln(IssuerLimit.Value)}":"Select an issuer or configure its reference limit";
    public string Summary=>IssuerLimit.HasValue?Exceeded?
        $"Exceeded by {LedgerRules.Pln(SelectedGross-IssuerLimit.Value)} · {ExceededOn:yyyy-MM-dd}":
        $"{LedgerRules.Pln(IssuerLimit.Value-SelectedGross)} remaining":"No issuer-specific comparison";
    public bool OperatorExceeded=>OperatorReference.HasValue&&OperatorGross>OperatorReference.Value;
    public string OperatorText=>OperatorReference.HasValue?
        $"All own issuers: {LedgerRules.Pln(OperatorGross)} / {LedgerRules.Pln(OperatorReference.Value)} reference"+
        (OperatorExceeded?$" · exceeded {OperatorExceededOn:yyyy-MM-dd}":""):
        $"All own issuers: {LedgerRules.Pln(OperatorGross)} · no verified operator reference";
}

internal static class InvoiceReportRules
{
    private static DateOnly? FirstExceeded(IEnumerable<InvoiceSalesRow> list,decimal? limit)
    {
        if(!limit.HasValue)return null;
        decimal total=0;foreach(var row in list.OrderBy(x=>x.SaleDate).ThenBy(x=>x.ID))
        {total+=row.Gross;if(total>limit.Value)return row.SaleDate;}
        return null;
    }
    internal static InvoiceQuarter[] Summarize(IEnumerable<InvoiceSalesRow> invoices,int year,int? issuer,decimal? issuerLimit,decimal? officialLimit)
    {
        if(!LedgerRules.ValidYear(year))throw new CatalogValidationException("Choose a valid year.");
        var rows=invoices.Where(x=>x.SaleDate.Year==year).ToArray();
        return Enumerable.Range(1,4).Select(q=>
        {
            var all=rows.Where(x=>x.Quarter==q).ToArray();
            var selected=all.Where(x=>!issuer.HasValue||x.IssuerId==issuer).ToArray();
            decimal? comparison=issuer.HasValue?issuerLimit:null;
            return new InvoiceQuarter(q,selected.Sum(x=>x.Gross),all.Sum(x=>x.Gross),selected.Length,comparison,
                FirstExceeded(selected,comparison),officialLimit,FirstExceeded(all,officialLimit));
        }).ToArray();
    }
    internal static InvoiceSalesRow[] Filter(IEnumerable<InvoiceSalesRow> rows,int year,int? quarter,int? issuer,string? search)
    {
        string term=search?.Trim()??"";
        return rows.Where(x=>x.SaleDate.Year==year&&(!quarter.HasValue||x.Quarter==quarter)&&(!issuer.HasValue||x.IssuerId==issuer)&&
            (term.Length==0||new[]{x.InvoiceNumber,x.Issuer,x.Buyer,x.ContractNumber,x.ID.ToString()}.Any(s=>s.Contains(term,StringComparison.OrdinalIgnoreCase))))
            .OrderBy(x=>x.IssuerId).ThenBy(x=>x.SaleDate).ThenBy(x=>x.ID).ToArray();
    }
}

internal sealed class InvoiceReportService
{
    private readonly Func<AppDbContext> _context;
    public InvoiceReportService(Func<AppDbContext>? context=null)=>_context=context??(()=>new AppDbContext());

    public async Task<InvoiceReportSnapshot> LoadAsync(CancellationToken ct)
    {
        await using var db=_context();
        // One projection per recorded header; lines are counted, never joined
        // into repeated header totals. Drafts and excluded local records do not count.
        var sales=await db.Invoices.AsNoTracking().Where(x=>x.Status==InvoiceRules.Recorded)
            .Select(x=>new InvoiceSalesRow(x.ID,x.IssuerContractorId,x.SellerName,x.BuyerClientId,x.BuyerName,x.ContractNumber,
                x.InvoiceNumber!,x.SaleDate,x.IssueDate,x.TotalNet,x.TotalVat,x.TotalGross,x.Lines.Count,x.LegacySaleId)).ToArrayAsync(ct);
        var historical=sales.Select(s=>s.IssuerId).Distinct().ToArray();
        var legacy=await db.SimplifiedSales.AsNoTracking().OrderByDescending(x=>x.SaleDate)
            .Select(x=>new LegacyArchiveRow(x.ID,x.IssuerName,x.BuyerName,x.SaleDate,x.AmountDue,x.Description,x.IsVoided,
                db.Invoices.Any(i=>i.LegacySaleId==x.ID&&i.Status==InvoiceRules.Recorded))).ToArrayAsync(ct);
        var issuers=await db.Contractors.AsNoTracking().Where(x=>x.IsIssuer||historical.Contains(x.ID)).OrderBy(x=>x.Company).ThenBy(x=>x.Name)
            .Select(x=>new ReportIssuer(x.ID,x.Company+" ("+x.Name+")",x.IssuerLimitsJson)).ToArrayAsync(ct);
        return new(sales,issuers,legacy);
    }
}

internal static class InvoiceReportExport
{
    internal static Dataset Definition {get;}=new("Invoice revenue","invoice_revenue","Recorded invoice headers by sale date and issuer.",
        new Field[]{new("Invoice ID",Width:80),new("Invoice number",Width:155),new("Issuer Contractor ID",Width:140),
            new("Issuer",Width:170),new("Buyer Client ID",Width:120),new("Buyer",Width:170),new("Contract",Width:140),
            new("Sale date"),new("Issue date"),new("Quarter",Width:80),new("Line count",Width:90),new("Net (PLN)"),new("VAT (PLN)"),
            new("Gross due (PLN)",Width:140),new("Cumulative gross in report (PLN)",Width:200)});
    internal static Row[] Prepare(IEnumerable<InvoiceSalesRow> rows)
    {
        decimal cumulative=0;return rows.Select(r=>{cumulative+=r.Gross;return new Row(new object?[]{r.ID,r.InvoiceNumber,r.IssuerId,r.Issuer,
            r.BuyerId,r.Buyer,r.ContractNumber,r.SaleDate.ToDateTime(TimeOnly.MinValue),r.IssueDate.ToDateTime(TimeOnly.MinValue),$"Q{r.Quarter}",
            r.LineCount,r.TotalNet,r.TotalVat,r.Gross,cumulative},r.SaleDate.ToDateTime(TimeOnly.MinValue));}).ToArray();
    }
}
