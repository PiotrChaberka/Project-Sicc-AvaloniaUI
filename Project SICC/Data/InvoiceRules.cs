using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Project_SICC.Data;

public sealed record InvoiceLineInput(int ProductId,string Description,string Unit,decimal Quantity,decimal UnitNet,string VatCode);
public sealed record InvoiceLineAmount(decimal Net,decimal Vat,decimal Gross);
public sealed record InvoiceTotals(decimal Net,decimal Vat,decimal Gross);
public sealed record InvoiceParty(int ID,string Label) { public override string ToString()=>Label; }
public sealed record InvoiceContractOption(int ID,int IssuerId,string Number,DateOnly Start,DateOnly End,bool IsActive)
{
    public bool ActiveOn(DateOnly date)=>IsActive&&date>=Start&&date<=End;
    public override string ToString()=> $"{Number} · {Start:yyyy-MM-dd} – {End:yyyy-MM-dd}";
}
public sealed record InvoiceProductOption(int ID,string Label,decimal SuggestedPrice,string ProductName)
{
    public override string ToString()=> $"{Label} · {LedgerRules.Pln(SuggestedPrice)}";
}
public sealed record LegacySaleOption(int ID,int IssuerId,int BuyerId,DateOnly SaleDate,decimal AmountDue,string Description,string? Reference)
{
    public override string ToString()=> $"#{ID} · {SaleDate:yyyy-MM-dd} · {LedgerRules.Pln(AmountDue)} · {Description}";
}
public sealed record InvoiceLineRow(int ID,int ProductId,int Position,string Description,string Unit,decimal Quantity,decimal UnitNet,string VatCode,decimal Net,decimal Vat,decimal Gross)
{
    public string QuantityText=>Quantity.ToString("0.####",CultureInfo.InvariantCulture);
    public string PriceText=>LedgerRules.Pln(UnitNet);
    public string GrossText=>LedgerRules.Pln(Gross);
}
public sealed record InvoiceRow(int ID,int IssuerId,int ContractId,int BuyerId,int? LegacySaleId,string SellerName,string SellerAddress,
    string? SellerTaxIdentifier,string BuyerName,string BuyerAddress,string? BuyerTaxIdentifier,string ContractNumber,
    DateOnly SaleDate,DateOnly IssueDate,DateOnly? PaymentDueDate,string? InvoiceNumber,string Status,string? IssueChannel,
    string? KsefReference,string? Notes,decimal TotalNet,decimal TotalVat,decimal TotalGross,string? VoidReason,IReadOnlyList<InvoiceLineRow> Lines)
{
    public string NumberText=>InvoiceNumber??$"Draft #{ID}";
    public string SaleDateText=>SaleDate.ToString("yyyy-MM-dd");
    public string IssueDateText=>IssueDate.ToString("yyyy-MM-dd");
    public string TotalText=>LedgerRules.Pln(TotalGross);
    public string VatText=>LedgerRules.Pln(TotalVat);
    public string LineCountText=> $"{Lines.Count} line(s)";
    public bool IsDraft=>Status==InvoiceRules.Draft;
    public bool IsRecorded=>Status==InvoiceRules.Recorded;
    public int Quarter=>LedgerRules.QuarterOf(SaleDate);
}
public sealed record InvoiceDraftInput(int IssuerId,int ContractId,int BuyerId,int? LegacySaleId,DateOnly SaleDate,DateOnly IssueDate,
    DateOnly? PaymentDueDate,string? InvoiceNumber,string? Notes,IReadOnlyList<InvoiceLineInput> Lines);

internal static class InvoiceRules
{
    internal const string Draft="Draft", Recorded="Recorded", Voided="Voided";
    internal static readonly string[] VatCodes={"zw","0","5","8","23"};

    internal static decimal ParseQuantity(string? text)
    {
        const NumberStyles styles=NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign|NumberStyles.AllowLeadingWhite|NumberStyles.AllowTrailingWhite;
        if(!decimal.TryParse(text,styles,CultureInfo.InvariantCulture,out var quantity)&&
           !decimal.TryParse(text,styles,CultureInfo.GetCultureInfo("pl-PL"),out quantity))
            throw new CatalogValidationException("Quantity must be a positive number (dot or comma).");
        return ValidateQuantity(quantity);
    }
    internal static decimal ValidateQuantity(decimal q)
    {
        if(q<=0||q>1000000m||decimal.Round(q,4)!=q)
            throw new CatalogValidationException("Quantity must be positive, at most 1,000,000 and four decimal places.");
        return q;
    }
    internal static InvoiceLineAmount Calculate(InvoiceLineInput item)
    {
        ValidateQuantity(item.Quantity);CatalogRules.ValidateMoney(item.UnitNet,"Unit price");
        if(item.ProductId<=0)throw new CatalogValidationException("Select a catalogue product.");
        CatalogRules.Required(item.Description,"a line description",300);
        CatalogRules.Required(item.Unit,"a unit",30);
        if(!VatCodes.Contains(item.VatCode))throw new CatalogValidationException("Choose a supported VAT code.");
        decimal rate=item.VatCode=="zw"?0:decimal.Parse(item.VatCode,CultureInfo.InvariantCulture);
        decimal net=decimal.Round(item.Quantity*item.UnitNet,2,MidpointRounding.AwayFromZero);
        CatalogRules.ValidateMoney(net,"Line net amount");
        decimal vat=decimal.Round(net*rate/100m,2,MidpointRounding.AwayFromZero);
        decimal gross=net+vat;CatalogRules.ValidateMoney(gross,"Line gross amount");
        return new(net,vat,gross);
    }
    internal static InvoiceTotals Total(IEnumerable<InvoiceLineInput> input)
    {
        var lines=input.ToArray();
        if(lines.Length==0||lines.Length>250)throw new CatalogValidationException("An invoice must have between 1 and 250 lines.");
        var amounts=lines.Select(Calculate).ToArray();
        decimal net=amounts.Sum(x=>x.Net),vat=amounts.Sum(x=>x.Vat),gross=amounts.Sum(x=>x.Gross);
        CatalogRules.ValidateMoney(gross,"Invoice total");
        if(gross<=0)throw new CatalogValidationException("Invoice total must be positive.");
        return new(net,vat,gross);
    }
    internal static void ValidateDates(DateOnly sale,DateOnly issue,DateOnly? due)
    {
        if(!LedgerRules.ValidYear(sale.Year)||!LedgerRules.ValidYear(issue.Year)||(due.HasValue&&!LedgerRules.ValidYear(due.Value.Year)))
            throw new CatalogValidationException("Invoice dates must be between 2000 and 2100.");
        if(due.HasValue&&due.Value<issue)throw new CatalogValidationException("Payment due date cannot precede the issue date.");
    }
    internal static string? Optional(string? text,int max,string label)
    {
        string? value=text?.Trim();
        if(value?.Length>max)throw new CatalogValidationException($"{label} is too long (maximum {max}).");
        return string.IsNullOrEmpty(value)?null:value;
    }

    internal static InvoiceRow[] Filter(IEnumerable<InvoiceRow> source,int year,int? quarter,int? issuer,string? search,bool recordedOnly)
    {
        string term=search?.Trim()??"";
        return source.Where(x=>x.SaleDate.Year==year&&(!quarter.HasValue||x.Quarter==quarter)&&
            (!issuer.HasValue||x.IssuerId==issuer)&&(!recordedOnly||x.IsRecorded)&&
            (term.Length==0||new[]{x.NumberText,x.BuyerName,x.SellerName,x.ContractNumber,x.ID.ToString()}.Any(s=>s.Contains(term,StringComparison.OrdinalIgnoreCase))||
             x.Lines.Any(l=>l.Description.Contains(term,StringComparison.OrdinalIgnoreCase))))
            .OrderBy(x=>x.IssuerId).ThenBy(x=>x.SaleDate).ThenBy(x=>x.ID).ToArray();
    }
}
