using System;
using System.Collections.Generic;
using System.Linq;
using static Project_SICC.ViewModels.SpreadsheetExportViewModel;

namespace Project_SICC.Data;

internal static class LedgerExport
{
    internal static Dataset Definition { get; }=new("Simplified records","simplified_records",
        "Sales ledger by designated issuer, buyer, sale date, due amount, receipts and status.",
        new Field[]{new("ID",Width:65),new("Issuer Contractor ID",Width:125),new("Issuer",Width:170),
            new("Buyer Client ID",Width:110),new("Buyer",Width:170),new("Sale date"),new("Quarter",Width:85),
            new("Description",Width:240),new("Document reference",Width:175),new("Recorded amount (PLN)",Width:140),new("Eligible due (PLN)",Width:140),
            new("Received on sale (PLN)",Width:150),new("Outstanding (PLN)",Width:140),new("Status",Width:100),new("Cumulative due in export (PLN)",Width:210) },
        "Sale date range","Sale status",new[]{"All statuses","Unpaid","Partly paid","Paid","Voided"});

    internal static Row[] Prepare(IEnumerable<LedgerSaleRow> records)
    {
        decimal cumulative=0;
        return records.Select(r=>
        {
            if(!r.IsVoided)cumulative+=r.AmountDue;
            return new Row(new object?[]{r.ID,r.IssuerContractorId,r.IssuerName,r.BuyerClientId,r.BuyerName,
                r.SaleDate.ToDateTime(TimeOnly.MinValue),$"Q{r.Quarter}",r.Description,r.DocumentReference,r.AmountDue,r.IsVoided?0m:r.AmountDue,r.Received,r.Outstanding,r.Status,cumulative},
                r.SaleDate.ToDateTime(TimeOnly.MinValue),r.Status);
        }).ToArray();
    }
}
