using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Microsoft.EntityFrameworkCore;
using Project_SICC.Data;
using Project_SICC.Views;

internal static class LedgerChecks
{
    internal static void VerifyRules(Action<bool,string> check)
    {
        LedgerSaleRow Make(int id,int issuer,DateOnly date,decimal due,bool voided=false,params LedgerPaymentRow[] payments)
            =>new(id,issuer,1,$"Issuer {issuer}","Buyer",date,due,"Sample",null,voided,payments);
        var rows=new[]{
            Make(1,1,new DateOnly(2027,1,1),10000m,false,new LedgerPaymentRow(1,new DateOnly(2027,4,1),500m,null,false)),
            Make(2,2,new DateOnly(2027,3,31),1137.50m),
            Make(3,1,new DateOnly(2027,3,31),0.01m),
            Make(4,1,new DateOnly(2027,4,1),2000m),
            Make(5,2,new DateOnly(2027,12,31),1000m),
            Make(6,1,new DateOnly(2026,12,31),10813.50m),
            Make(7,1,new DateOnly(2027,2,1),100000m,true),
            Make(8,1,new DateOnly(2028,1,1),500m)};
        var exact=LedgerRules.Summarize(rows.Where(r=>r.ID!=3),2027,1,11137.50m);
        check(!exact[0].Exceeded&&exact[0].Remaining==0,"Exact quarter limit is not exceeded");
        var summary=LedgerRules.Summarize(rows,2027,1,11137.50m);
        check(summary[0].Exceeded&&summary[0].Excess==0.01m&&summary[0].FirstExceededDate==new DateOnly(2027,3,31),"One grosz over identifies first exceeded date");
        check(summary[0].OperatorDue==11137.51m&&summary[0].SelectedIssuerDue==10000.01m,"Issuer filter does not reduce operator threshold total");
        check(summary[1].OperatorDue==2000m&&!summary[1].Exceeded&&summary[1].CashReceived==500m,"April starts new quarter; cash receipt stays separate");
        check(summary[3].OperatorDue==1000m,"December sale belongs in fourth quarter");
        check(LedgerRules.Summarize(rows,2026,null,10813.50m)[3].Remaining==0,"Historic year-specific limit");
        check(!LedgerRules.Summarize(rows,2028,null,null)[0].HasLimit,"Unknown future year does not reuse threshold");
        check(LedgerRules.Filter(rows,2027,1,1,null,false).Length==2,"Selected issuer and quarter filter exclude voided sales");
        check(LedgerRules.Filter(rows,2027,1,1,null,true).Length==3,"Voided records can be inspected without affecting totals");
        check(LedgerRules.Filter(rows,2027,null,2,"Buyer",false).Length==2,"Search and issuer grouping");
    }

    internal static async Task VerifyDatabase(DbContextOptions<AppDbContext> options,string dir,Action<bool,string> check)
    {
        var service=new SimplifiedLedgerService(()=>new AppDbContext(options));
        int issuer1,issuer2,buyerId,supplierId;
        await using(var db=new AppDbContext(options))
        {
            var a=new Contractor{Company="Ledger Issuer A",Name="Synthetic seller",IsIssuer=true};
            var b=new Contractor{Company="Ledger Issuer B",Name="Synthetic seller",IsIssuer=true};
            var supplier=new Contractor{Company="Ledger Supplier",Name="Synthetic supplier",IsIssuer=false};
            var buyer=new Client{IsBusiness=true,CompanyName="Ledger Buyer Company",TaxIdentifier="TEST-NIP",Address="Synthetic only",CompanyType="Test",Name="",Surname="",PESEL=""};
            db.AddRange(a,b,supplier,buyer);await db.SaveChangesAsync();
            issuer1=a.ID;issuer2=b.ID;supplierId=supplier.ID;buyerId=buyer.Id;
        }
        var snapshot=await service.LoadAsync(CancellationToken.None);
        check(snapshot.Limits.Any(x=>x.Year==2026&&x.Amount==10813.50m)&&snapshot.Limits.Any(x=>x.Year==2027&&x.Amount==11137.50m),"Official reference years seeded");
        check(snapshot.Issuers.Any(x=>x.ID==issuer1)&&!snapshot.Issuers.Any(x=>x.ID==supplierId),"Only designated own issuers offered");
        try{await service.SaveSaleAsync(null,supplierId,buyerId,new DateOnly(2027,1,1),1m,"Invalid supplier",null,null,CancellationToken.None);check(false,"Reject supplier sale");}
        catch(CatalogValidationException){check(true,"Supplier cannot be selected as issuer");}
        int sale1=await service.SaveSaleAsync(null,issuer1,buyerId,new DateOnly(2027,1,1),10000m,"Web service","QA-2027-1",null,CancellationToken.None);
        int sale2=await service.SaveSaleAsync(null,issuer2,buyerId,new DateOnly(2027,3,31),1137.51m,"Design service","QA-2027-2",null,CancellationToken.None);
        try{await service.SaveSaleAsync(null,issuer1,buyerId,new DateOnly(2027,1,2),1m,"Duplicate","qa-2027-1",null,CancellationToken.None);check(false,"Reject duplicate reference");}
        catch(CatalogValidationException){check(true,"Duplicate issuer document reference rejected");}
        await service.AddPaymentAsync(sale1,new DateOnly(2027,4,1),350m,"Synthetic part payment",CancellationToken.None);
        snapshot=await service.LoadAsync(CancellationToken.None);
        var row=snapshot.Sales.Single(x=>x.ID==sale1);
        check(row.Received==350m&&row.Outstanding==9650m&&row.Status=="Partly paid","Partial receipt tracked separately");
        try{await service.AddPaymentAsync(sale1,new DateOnly(2027,4,2),10000m,null,CancellationToken.None);check(false,"Reject excess payment");}
        catch(CatalogValidationException){check(true,"Overpayment rejected");}
        var totals=LedgerRules.Summarize(snapshot.Sales,2027,issuer1,11137.50m);
        check(totals[0].Exceeded&&totals[0].OperatorDue==11137.51m&&totals[1].CashReceived==350m,"Real database rows aggregate across issuers and payment quarters");
        await using(var db=new AppDbContext(options))
        {
            var issuer=await db.Contractors.FindAsync(issuer1);issuer!.Company="Renamed issuer";
            var buyer=await db.Clients.FindAsync(buyerId);buyer!.CompanyName="Renamed buyer";await db.SaveChangesAsync();
        }
        await service.SaveSaleAsync(sale1,issuer1,buyerId,new DateOnly(2027,1,1),10000m,"Corrected description","QA-2027-1","Fix description",CancellationToken.None);
        snapshot=await service.LoadAsync(CancellationToken.None);row=snapshot.Sales.Single(x=>x.ID==sale1);
        check(row.IssuerName=="Ledger Issuer A"&&row.BuyerName=="Ledger Buyer Company","Saved sale snapshots survive party edits");
        try{await service.VoidSaleAsync(sale1,"Test",CancellationToken.None);check(false,"Void with payment rejected");}
        catch(CatalogValidationException){check(true,"Paid sale cannot be voided without correction");}
        await service.ReversePaymentAsync(sale1,row.Payments.Single().ID,"Incorrect receipt",CancellationToken.None);
        await service.VoidSaleAsync(sale1,"Synthetic cancellation",CancellationToken.None);
        snapshot=await service.LoadAsync(CancellationToken.None);
        check(snapshot.Sales.Single(x=>x.ID==sale1).IsVoided&&snapshot.Sales.Single(x=>x.ID==sale1).Payments.Single().IsReversed,"Voids and reversals retained");
        check(LedgerRules.Summarize(snapshot.Sales,2027,null,11137.50m)[0].OperatorDue==1137.51m,"Voided sale excluded from current totals");
        await service.SaveLimitAsync(2028,12000m,"Synthetic configuration test",CancellationToken.None);
        snapshot=await service.LoadAsync(CancellationToken.None);
        check(snapshot.Limits.Single(x=>x.Year==2028).Amount==12000m,"Future custom reference limit persists with source");
        await using(var db=new AppDbContext(options))
        {
            check(await db.Set<SimplifiedSaleAudit>().CountAsync(x=>x.SaleId==sale1)==5,"Create, correction, receipt, reversal and void audited");
            try{var existing=await db.Clients.FindAsync(buyerId);db.Remove(existing!);await db.SaveChangesAsync();check(false,"Restrictive buyer deletion");}
            catch(DbUpdateException){check(true,"Database prevents deleting buyer referenced by sales");}
        }
        var visible=LedgerRules.Filter(snapshot.Sales,2027,1,issuer2,null,false);
        var export=LedgerExport.Prepare(visible);
        check(export.Length==1&&visible[0].ID==sale2,"CSV/XLSX export receives only filtered issuer records");
        var dataset=LedgerExport.Definition;var cols=Enumerable.Range(0,dataset.Fields.Length).ToArray();
        string csv=Path.Combine(dir,"ledger-check.csv"),xlsx=Path.Combine(dir,"ledger-check.xlsx");
        await SpreadsheetFileWriter.WriteAsync(csv,dataset,cols,export,true,';',false,CancellationToken.None);
        await SpreadsheetFileWriter.WriteAsync(xlsx,dataset,cols,export,false,';',false,CancellationToken.None);
        check(File.ReadAllText(csv).Contains("Ledger Issuer B")&&!File.ReadAllText(csv).Contains("Ledger Issuer A"),"CSV contains only selected issuer");
        using var zip=ZipFile.OpenRead(xlsx);using var stream=zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        check(XDocument.Load(stream).Descendants(ns+"row").Count()==2,"XLSX ledger export has header and one filtered record");
    }

    internal static void VerifyUi(DbContextOptions<AppDbContext> options,Action<bool,string> check)
    {
        var service=new SimplifiedLedgerService(()=>new AppDbContext(options));
        var v=new SimplifiedRecordsPageView(service);
        T C<T>(string name) where T:Control=>v.FindControl<T>(name)!;
        var window=new Window{Width=1100,Height=760,Content=v,ShowActivated=false,ShowInTaskbar=false,Position=new PixelPoint(-10000,-10000),SystemDecorations=SystemDecorations.None};
        void Pump(){Dispatcher.UIThread.RunJobs();Thread.Sleep(10);}
        void Wait(Func<bool> done,string name){var sw=Stopwatch.StartNew();while(!done()&&sw.Elapsed<TimeSpan.FromSeconds(15))Pump();check(done(),name);}
        void Click(string name)=>C<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.Show();window.UpdateLayout();
        try
        {
            Wait(()=>C<TextBlock>("DbStatus").Text=="Connected","Ledger UI connects to synthetic DB");
            C<TextBox>("YearInput").Text="2027";Wait(()=>C<ItemsControl>("QuarterCards").ItemsSource?.Cast<object>().Count()==4,"Four calendar-quarter dashboard cards load");
            var issuer=C<ComboBox>("ReportIssuer").ItemsSource!.Cast<LedgerPartyOption>().Single(x=>x.Label.Contains("Ledger Issuer B"));
            C<ComboBox>("ReportIssuer").SelectedItem=issuer;Wait(()=>C<ListBox>("SalesList").ItemsSource?.Cast<object>().Count()==1,"Issuer UI filter selects only its sales");
            check(C<Button>("ExportButton").IsEnabled,"Filtered report export enabled");
            var all=C<ComboBox>("ReportIssuer").ItemsSource!.Cast<LedgerPartyOption>().First();
            C<ComboBox>("ReportIssuer").SelectedItem=all;
            Click("NewButton");Pump();
            C<ComboBox>("IssuerInput").SelectedItem=C<ComboBox>("IssuerInput").ItemsSource!.Cast<LedgerPartyOption>().Single(x=>x.ID==issuer.ID);
            C<ComboBox>("BuyerInput").SelectedItem=C<ComboBox>("BuyerInput").ItemsSource!.Cast<LedgerPartyOption>().Single(x=>x.Label=="Renamed buyer");
            C<DatePicker>("SaleDateInput").SelectedDate=new DateTimeOffset(2027,6,30,0,0,0,TimeSpan.Zero);
            C<TextBox>("DueInput").Text="350,00";C<TextBox>("DescriptionInput").Text="Test UI sale";C<TextBox>("ReferenceInput").Text="QA-UI-1";
            Click("SaveSaleButton");Wait(()=>C<TextBlock>("StatusText").Text=="Sale recorded.","Ledger UI creates synthetic sale");
            C<TextBox>("PaymentAmountInput").Text="100,00";C<DatePicker>("PaymentDateInput").SelectedDate=new DateTimeOffset(2027,7,1,0,0,0,TimeSpan.Zero);
            Click("RecordPaymentButton");Wait(()=>C<TextBlock>("StatusText").Text=="Payment recorded.","Ledger UI records partial payment");
            check(C<TextBlock>("PaymentTitle").Text!.Contains("100"),"Payment panel reflects received amount");
        }
        finally{window.Close();}
    }
}