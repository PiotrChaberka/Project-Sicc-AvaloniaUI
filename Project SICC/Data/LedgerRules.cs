using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Project_SICC.Data;

public sealed record LedgerPaymentRow(int ID, DateOnly PaymentDate, decimal Amount, string? Note, bool IsReversed)
{
    public string DateText => PaymentDate.ToString("yyyy-MM-dd");
    public string AmountText => LedgerRules.Pln(Amount);
    public string Status => IsReversed ? "Reversed" : "Recorded";
}

public sealed record LedgerSaleRow(int ID, int IssuerContractorId, int BuyerClientId, string IssuerName,
    string BuyerName, DateOnly SaleDate, decimal AmountDue, string Description, string? DocumentReference,
    bool IsVoided, IReadOnlyList<LedgerPaymentRow> Payments)
{
    public decimal Received => Payments.Where(p=>!p.IsReversed).Sum(p=>p.Amount);
    public decimal Outstanding => IsVoided ? 0 : AmountDue-Received;
    public string Status => IsVoided ? "Voided" : Received==0 ? "Unpaid" : Received>=AmountDue ? "Paid" : "Partly paid";
    public string DateText => SaleDate.ToString("yyyy-MM-dd");
    public string DueText => LedgerRules.Pln(AmountDue);
    public string ReceivedText => LedgerRules.Pln(Received);
    public int Quarter => LedgerRules.QuarterOf(SaleDate);
}

public sealed record LedgerAuditRow(int SaleId, DateTime OccurredAt, string EventType, string Details, string? Reason)
{
    public string TimeText => OccurredAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
}

public sealed record LedgerPartyOption(int ID,string Label)
{
    public override string ToString() => ID==0?Label:$"#{ID} · {Label}";
}

public sealed record LedgerQuarter(int Quarter,decimal OperatorDue,decimal SelectedIssuerDue,
    decimal CashReceived,decimal? Limit,DateOnly? FirstExceededDate)
{
    public string Title => $"Q{Quarter}";
    public bool HasLimit => Limit.HasValue;
    public string LimitText => Limit.HasValue ? $"Reference limit: {LedgerRules.Pln(Limit.Value)}" : "Reference limit not configured";
    public decimal? Remaining => Limit.HasValue ? Math.Max(0,Limit.Value-OperatorDue) : null;
    public decimal? Excess => Limit.HasValue ? Math.Max(0,OperatorDue-Limit.Value) : null;
    public bool Exceeded => Limit.HasValue && OperatorDue>Limit.Value;
    public double Percent => Limit is >0 ? Math.Min(100,(double)(OperatorDue/Limit.Value*100m)) : 0;
    public string OperatorText => LedgerRules.Pln(OperatorDue);
    public string Summary => Limit.HasValue
        ? Exceeded ? $"Exceeded by {LedgerRules.Pln(Excess!.Value)} — {FirstExceededDate:yyyy-MM-dd}"
            : $"{LedgerRules.Pln(Remaining!.Value)} remaining"
        : "No verified limit configured";
    public string SelectedText => $"Selected issuer(s): {LedgerRules.Pln(SelectedIssuerDue)}";
    public string CashText => $"Cash received this quarter: {LedgerRules.Pln(CashReceived)}";
}

public static class LedgerRules
{
    private static readonly CultureInfo Polish = CultureInfo.GetCultureInfo("pl-PL");
    public static string Pln(decimal amount) => amount.ToString("N2",Polish)+" zł";
    public static int QuarterOf(DateOnly date) => (date.Month-1)/3+1;
    public static bool ValidYear(int year) => year is >=2000 and <=2100;

    // One operator per local SICC installation. The legal-limit figure includes
    // all historical issuer profiles, regardless of report filters or current flags.
    public static LedgerQuarter[] Summarize(IEnumerable<LedgerSaleRow> source,int year,int? issuer,decimal? limit)
    {
        if(!ValidYear(year)) throw new CatalogValidationException("Choose a year between 2000 and 2100.");
        if(limit is <=0) throw new CatalogValidationException("Quarterly limit must be positive.");
        var rows=source.Where(r=>!r.IsVoided).ToArray();
        return Enumerable.Range(1,4).Select(q=>
        {
            var sales=rows.Where(r=>r.SaleDate.Year==year&&r.Quarter==q).OrderBy(r=>r.SaleDate).ThenBy(r=>r.ID).ToArray();
            decimal total=0; DateOnly? exceeded=null;
            foreach(var sale in sales)
            {
                total+=sale.AmountDue;
                if(limit.HasValue&&total>limit.Value&&exceeded is null) exceeded=sale.SaleDate;
            }
            decimal selected=sales.Where(r=>!issuer.HasValue||r.IssuerContractorId==issuer).Sum(r=>r.AmountDue);
            decimal cash=rows.Where(r=>!issuer.HasValue||r.IssuerContractorId==issuer)
                .SelectMany(r=>r.Payments).Where(p=>!p.IsReversed&&p.PaymentDate.Year==year&&QuarterOf(p.PaymentDate)==q).Sum(p=>p.Amount);
            return new LedgerQuarter(q,total,selected,cash,limit,exceeded);
        }).ToArray();
    }

    public static LedgerSaleRow[] Filter(IEnumerable<LedgerSaleRow> rows,int year,int? quarter,int? issuer,string? search,bool includeVoided)
    {
        string term=search?.Trim()??"";
        return rows.Where(r=>r.SaleDate.Year==year&&(!quarter.HasValue||r.Quarter==quarter)&&
            (!issuer.HasValue||r.IssuerContractorId==issuer)&&(includeVoided||!r.IsVoided)&&
            (term.Length==0||new[]{r.ID.ToString(),r.IssuerName,r.BuyerName,r.Description,r.DocumentReference??""}
                .Any(x=>x.Contains(term,StringComparison.OrdinalIgnoreCase))))
            .OrderBy(r=>r.IssuerContractorId).ThenBy(r=>r.SaleDate).ThenBy(r=>r.ID).ToArray();
    }
}
