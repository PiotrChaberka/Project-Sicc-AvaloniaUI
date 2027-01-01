using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Microsoft.EntityFrameworkCore;
using Project_SICC.Data;
using Project_SICC.Views;

internal static class InvoiceReportChecks
{
    internal static void VerifyRules(Action<bool,string> check)
    {
        check(IssuerLimitRules.Official(2027).Amount==11137.50m&&IssuerLimitRules.Official(2026).Amount==10813.50m,"Verified annual reference defaults");
        check(!IssuerLimitRules.Official(2028).Amount.HasValue,"Unknown year has no inherited limit");
        string settings=IssuerLimitRules.Set(null,2027,12000m,"Test custom reference");
        settings=IssuerLimitRules.Set(settings,2026,10000m,"Test historical reference");
        check(IssuerLimitRules.Get(settings,2027).Amount==12000m&&IssuerLimitRules.Get(settings,2026).Amount==10000m,"Issuer retains separate limits by year");
        settings=IssuerLimitRules.Clear(settings,2027);
        check(IssuerLimitRules.Get(settings,2027).Amount==11137.50m&&IssuerLimitRules.Get(settings,2026).Amount==10000m,"Reset one year preserves other overrides");
        check(IssuerLimitRules.Get("invalid-json",2027).IsInvalid,"Corrupt issuer limit reported, not silently trusted");
        InvoiceSalesRow Make(int id,int issuer,DateOnly date,decimal gross,int lines)=>new(id,issuer,"Issuer "+issuer,1,"Buyer","Contract","NR"+id,date,date.AddDays(10),gross,0,gross,lines,null);
        var rows=new[]{
            Make(1,1,new DateOnly(2027,1,1),10000m,5),Make(2,1,new DateOnly(2027,3,31),1137.50m,2),
            Make(3,2,new DateOnly(2027,3,31),.01m,3),Make(4,1,new DateOnly(2027,4,1),2000m,1),
            Make(5,1,new DateOnly(2026,12,31),1000m,2)};
        var q=InvoiceReportRules.Summarize(rows,2027,1,11137.50m,11137.50m);
        check(q[0].SelectedGross==11137.50m&&q[0].Count==2&&!q[0].Exceeded,"Multiple lines count one invoice; equality not a breach");
        check(q[0].OperatorGross==11137.51m&&q[0].OperatorExceeded&&q[0].OperatorExceededOn==new DateOnly(2027,3,31),"All-issuer reference aggregates without report filter");
        check(q[1].SelectedGross==2000m&&q[1].Count==1,"April begins new quarter");
        check(InvoiceReportRules.Summarize(rows,2026,1,1000m,10813.50m)[3].SelectedGross==1000m,"Sale date rather than January issue date determines year and quarter");
        check(InvoiceReportRules.Filter(rows,2027,1,1,null).Length==2,"Issuer and calendar-quarter report filter");
    }

    internal static async Task VerifyDatabase(DbContextOptions<AppDbContext> options,string dir,Action<bool,string> check)
    {
        var invoices=new InvoiceService(()=>new AppDbContext(options));var contractorService=new ContractorService(()=>new AppDbContext(options));
        var data=await invoices.LoadAsync(CancellationToken.None);
        var issued=data.Invoices.Single(x=>x.InvoiceNumber=="TEST/1/2027");
        var issuer=issued.IssuerId;
        await contractorService.SaveIssuerLimitAsync(issuer,2026,400m,"Synthetic 2026 reference");
        await contractorService.SaveIssuerLimitAsync(issuer,2027,5000m,"Synthetic 2027 reference");
        var report=new InvoiceReportService(()=>new AppDbContext(options));
        var snapshot=await report.LoadAsync(CancellationToken.None);
        var profile=snapshot.Issuers.Single(x=>x.ID==issuer);
        check(IssuerLimitRules.Get(profile.LimitsJson,2026).Amount==400m&&IssuerLimitRules.Get(profile.LimitsJson,2027).Amount==5000m,"Issuer-specific limits persist in Contractor profile");
        var q=InvoiceReportRules.Summarize(snapshot.Sales,2026,issuer,IssuerLimitRules.Get(profile.LimitsJson,2026).Amount,10813.50m);
        check(q[3].SelectedGross==347.60m&&q[3].Count==1,"Report projects one recorded invoice header with two product lines");
        check(snapshot.Legacy.Any(x=>x.Reconciled)&&snapshot.Legacy.Any(x=>!x.Reconciled&&!x.IsVoided),"Legacy data retained and reconciliation state shown");
        check(snapshot.Sales.All(x=>x.ID>0)&&snapshot.Sales.Single(x=>x.ID==issued.ID).LineCount==2,"Invoice-only report preserves line count");
        var draft=await invoices.SaveDraftAsync(null,new InvoiceDraftInput(issued.IssuerId,issued.ContractId,issued.BuyerId,null,new DateOnly(2027,1,1),new DateOnly(2027,1,1),
            null,"Synthetic draft excluded",null,issued.Lines.Select(x=>new InvoiceLineInput(x.ProductId,x.Description,x.Unit,x.Quantity,x.UnitNet,x.VatCode)).ToArray()),CancellationToken.None);
        snapshot=await report.LoadAsync(CancellationToken.None);
        check(snapshot.Sales.All(x=>x.ID!=draft),"Draft cannot inflate report");
        var rows=InvoiceReportRules.Filter(snapshot.Sales,2026,4,issuer,null);
        var dataset=InvoiceReportExport.Definition;var cols=Enumerable.Range(0,dataset.Fields.Length).ToArray();var prepared=InvoiceReportExport.Prepare(rows);
        string csv=Path.Combine(dir,"invoice-revenue-check.csv"),xlsx=Path.Combine(dir,"invoice-revenue-check.xlsx");
        await SpreadsheetFileWriter.WriteAsync(csv,dataset,cols,prepared,true,';',false,CancellationToken.None);
        await SpreadsheetFileWriter.WriteAsync(xlsx,dataset,cols,prepared,false,';',false,CancellationToken.None);
        check(rows.Length==1&&File.ReadAllText(csv).Contains("347,60")&&File.ReadLines(csv).Count()==2,"Filtered CSV matches exact invoice total without duplicate lines");
        check(File.Exists(xlsx)&&new FileInfo(xlsx).Length>1000,"Filtered invoice XLSX generated");
    }

    internal static void VerifyUi(DbContextOptions<AppDbContext> options,Action<bool,string> check)
    {
        var view=new SimplifiedRecordsPageView(new InvoiceReportService(()=>new AppDbContext(options)));
        T C<T>(string name) where T:Control=>view.FindControl<T>(name)!;
        var window=new Window{Width=1100,Height=760,Content=view,ShowActivated=false,ShowInTaskbar=false,Position=new PixelPoint(-10000,-10000),SystemDecorations=SystemDecorations.None};
        void Pump(){Dispatcher.UIThread.RunJobs();Thread.Sleep(10);}
        void Wait(Func<bool> done,string name){var sw=Stopwatch.StartNew();while(!done()&&sw.Elapsed<TimeSpan.FromSeconds(15))Pump();check(done(),name);}
        window.Show();window.UpdateLayout();
        try
        {
            Wait(()=>C<TextBlock>("DbStatus").Text=="Connected","Read-only invoice report loads");
            C<TextBox>("YearInput").Text="2026";
            C<ComboBox>("ReportIssuer").SelectedItem=C<ComboBox>("ReportIssuer").ItemsSource!.Cast<ReportIssuer>().Single(x=>x.Label.Contains("New Seller Name"));
            C<ComboBox>("QuarterInput").SelectedIndex=4;
            Wait(()=>C<ListBox>("SalesList").ItemsSource?.Cast<object>().Count()==1,"Issuer and sale-year filter only recorded invoice");
            var quarters=C<ItemsControl>("QuarterCards").ItemsSource!.Cast<InvoiceQuarter>().ToArray();
            check(quarters[3].SelectedGross==347.60m&&quarters[3].IssuerLimit==400m,"Quarter dashboard reads selected contractor's stored limit");
            check(C<Button>("ExportButton").IsEnabled&&view.FindControl<Button>("SaveSaleButton") is null,"Report is read-only and export is enabled");
            check(C<Border>("LegacyPanel").IsVisible&&C<TextBlock>("LegacyStatus").Text!.Contains("unreconciled"),"Legacy records visible without counting them again");
        }
        finally{window.Close();}

        var detail=new ContractorDetailsView(new ContractorService(()=>new AppDbContext(options)));
        T D<T>(string name) where T:Control=>detail.FindControl<T>(name)!;
        var form=new Window{Width=1100,Height=760,Content=detail,ShowActivated=false,ShowInTaskbar=false,Position=new PixelPoint(-10000,-10000),SystemDecorations=SystemDecorations.None};
        form.Show();form.UpdateLayout();
        try
        {
            Wait(()=>D<TextBlock>("DbStatus").Text=="Connected","Contractor limit editor loads profiles");
            D<ListBox>("DirectoryList").SelectedItem=D<ListBox>("DirectoryList").ItemsSource!.Cast<Contractor>().Single(x=>x.Company=="New Seller Name");
            D<TextBox>("IssuerLimitYear").Text="2027";Pump();
            Wait(()=>D<Border>("IssuerLimitPanel").IsVisible&&D<TextBox>("IssuerLimitAmount").Text=="5000.00","Contractor profile displays persisted annual limit");
            D<TextBox>("IssuerLimitAmount").Text="5500,50";D<TextBox>("IssuerLimitSource").Text="Synthetic UI update";
            D<Button>("SaveIssuerLimitButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(()=>D<TextBlock>("StatusText").Text?.Contains("reference limit for 2027") == true,"Contractor UI saves year-specific reference");
            using(var db=new AppDbContext(options))
            {
                var issuer=db.Contractors.Single(x=>x.Company=="New Seller Name");
                check(IssuerLimitRules.Get(issuer.IssuerLimitsJson,2027).Amount==5500.50m&&IssuerLimitRules.Get(issuer.IssuerLimitsJson,2026).Amount==400m,"Saved UI limit preserves another year");
            }
        }
        finally{form.Close();}
    }
}