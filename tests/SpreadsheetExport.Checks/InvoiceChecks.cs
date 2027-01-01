using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Project_SICC.Data;
using Project_SICC.Views;

internal static class InvoiceChecks
{
    internal static void VerifyRules(Action<bool,string> check)
    {
        var lines=new[]{new InvoiceLineInput(1,"Usługa","szt.",2m,100m,"zw"),new InvoiceLineInput(2,"Projekt","godz.",1.5m,80m,"23")};
        var total=InvoiceRules.Total(lines);
        check(total.Net==320m&&total.Vat==27.60m&&total.Gross==347.60m,"Multiple invoice lines aggregate net, VAT and gross once");
        check(InvoiceRules.ParseQuantity("1,25")==1.25m,"Decimal comma quantities");
        check(InvoiceRules.Calculate(new InvoiceLineInput(1,"Test","szt.",3m,0.01m,"23")).Vat==0.01m,"Line VAT rounds to cents");
        try{InvoiceRules.Total(Array.Empty<InvoiceLineInput>());check(false,"Reject empty invoice");}catch(CatalogValidationException){check(true,"Reject empty invoice");}
        try{InvoiceRules.Total(new[]{lines[0] with{Quantity=0}});check(false,"Reject zero quantity");}catch(CatalogValidationException){check(true,"Reject zero quantity");}
        try{InvoiceRules.Total(new[]{lines[0] with{VatCode="19"}});check(false,"Reject income-tax rate as VAT");}catch(CatalogValidationException){check(true,"Reject income-tax rate as VAT");}
    }

    internal static async Task VerifyDatabase(DbContextOptions<AppDbContext> options,string dir,Action<bool,string> check)
    {
        var service=new InvoiceService(()=>new AppDbContext(options));
        int issuer,buyer,contract,otherContract,product1,product2,legacy;
        DateOnly sale=new(2026,12,31),issue=new(2027,1,1);
        await using(var db=new AppDbContext(options))
        {
            var seller=new Contractor{Company="Invoice Issuer Żółć",Name="Synthetic",IsIssuer=true,BillingAddress="Testowa 1",TaxIdentifier="TEST-NIP-ISSUER"};
            var other=new Contractor{Company="Other Invoice Issuer",Name="Synthetic",IsIssuer=true,BillingAddress="Testowa 2"};
            var customer=new Client{IsBusiness=true,CompanyName="Invoice Buyer Łódź",TaxIdentifier="TEST-NIP-BUYER",Address="Standard address",BillingAddress="Billing address",CompanyType="Test",Name="",Surname="",PESEL=""};
            var p1=new Product{Company="Synthetic",ProductName="Usługa internetowa",SuggestedPrice=100m};
            var p2=new Product{Company="Synthetic",ProductName="Projekt graficzny",SuggestedPrice=80m};
            db.AddRange(seller,other,customer,p1,p2);await db.SaveChangesAsync();
            var c1=new Contract{ContractorID=seller.ID,ContractNumber="INV-CONTRACT",IsActive=true,StartDate=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc),EndDate=new DateTime(2027,12,31,0,0,0,DateTimeKind.Utc),Value=5000m};
            var c2=new Contract{ContractorID=other.ID,ContractNumber="WRONG-CONTRACT",IsActive=true,StartDate=c1.StartDate,EndDate=c1.EndDate,Value=1000m};
            db.AddRange(c1,c2);await db.SaveChangesAsync();
            var old=new SimplifiedSale{IssuerContractorId=seller.ID,BuyerClientId=customer.Id,IssuerName=seller.Company,BuyerName=customer.CompanyName!,SaleDate=sale,AmountDue=347.60m,Description="Synthetic legacy sale",CreatedAt=DateTime.UtcNow,UpdatedAt=DateTime.UtcNow};
            db.Add(old);await db.SaveChangesAsync();
            issuer=seller.ID;buyer=customer.Id;contract=c1.ID;otherContract=c2.ID;product1=p1.ID;product2=p2.ID;legacy=old.ID;
        }
        var x=new InvoiceDraftInput(issuer,contract,buyer,legacy,sale,issue,null,"TEST/1/2027",null,
            new[]{new InvoiceLineInput(product1,"Usługa internetowa","szt.",2m,100m,"zw"),
                  new InvoiceLineInput(product2,"Projekt graficzny","godz.",1.5m,80m,"23")});
        try{await service.SaveDraftAsync(null,x with{ContractId=otherContract},CancellationToken.None);check(false,"Reject wrong contract");}
        catch(CatalogValidationException){check(true,"Wrong issuer contract rejected");}
        try{await service.SaveDraftAsync(null,x with{SaleDate=new DateOnly(2025,12,31),LegacySaleId=null},CancellationToken.None);check(false,"Reject sale outside contract");}
        catch(CatalogValidationException){check(true,"Sale date outside contract rejected");}
        int id=await service.SaveDraftAsync(null,x,CancellationToken.None);
        var workspace=await service.LoadAsync(CancellationToken.None);var row=workspace.Invoices.Single(i=>i.ID==id);
        check(row.IsDraft&&row.Lines.Count==2&&row.TotalGross==347.60m,"Multi-line invoice draft persists correct total");
        check(row.SaleDate.Year==2026&&row.IssueDate.Year==2027&&row.Quarter==4,"Separate sale and issue dates retained");
        check(row.BuyerAddress=="Billing address"&&row.SellerName=="Invoice Issuer Żółć","Historical names and billing address snapshot");
        check(workspace.LegacySales.Any(l=>l.ID==legacy)&&row.LegacySaleId==legacy,"Legacy sale retained and linked, not duplicated");
        await service.SaveDraftAsync(id,x with{Notes="Corrected draft note"},CancellationToken.None);
        workspace=await service.LoadAsync(CancellationToken.None);row=workspace.Invoices.Single(i=>i.ID==id);
        check(row.Lines.Count==2&&row.Notes=="Corrected draft note","Draft lines can be replaced atomically");
        try{await service.RecordIssuedAsync(id,"TEST/1/2027","KSeF","TEST-REF",false,CancellationToken.None);check(false,"Reject unconfirmed issue");}
        catch(CatalogValidationException){check(true,"Explicit external issuance confirmation required");}
        try{await service.RecordIssuedAsync(id,"TEST/1/2027","KSeF",null,true,CancellationToken.None);check(false,"Reject missing KSeF reference");}
        catch(CatalogValidationException){check(true,"KSeF recording requires an external reference");}
        await service.RecordIssuedAsync(id,"TEST/1/2027","KSeF","SYNTHETIC-KSEF-TEST",true,CancellationToken.None);
        workspace=await service.LoadAsync(CancellationToken.None);row=workspace.Invoices.Single(i=>i.ID==id);
        check(row.IsRecorded&&row.KsefReference=="SYNTHETIC-KSEF-TEST","External invoice recorded once with KSeF reference");
        try{await service.SaveDraftAsync(id,x,CancellationToken.None);check(false,"Recorded immutable");}catch(CatalogValidationException){check(true,"Recorded invoice cannot be edited");}
        try{await service.DeleteDraftAsync(id,CancellationToken.None);check(false,"Recorded cannot be deleted");}catch(CatalogValidationException){check(true,"Recorded invoice protected from deletion");}
        var second=await service.SaveDraftAsync(null,x with {LegacySaleId=null,InvoiceNumber="SECOND"},CancellationToken.None);
        try{await service.RecordIssuedAsync(second,"test/1/2027","Other permitted channel",null,true,CancellationToken.None);check(false,"Reject duplicate issued number");}
        catch(CatalogValidationException){check(true,"Duplicate invoice number rejected for issuer");}
        await service.DeleteDraftAsync(second,CancellationToken.None);
        workspace=await service.LoadAsync(CancellationToken.None);
        check(workspace.Invoices.All(i=>i.ID!=second),"Unissued draft and lines may be deleted explicitly");
        await using(var db=new AppDbContext(options))
        {
            var seller=await db.Contractors.FindAsync(issuer);seller!.Company="New Seller Name";var b=await db.Clients.FindAsync(buyer);b!.CompanyName="New Buyer Name";await db.SaveChangesAsync();
        }
        workspace=await service.LoadAsync(CancellationToken.None);row=workspace.Invoices.Single(i=>i.ID==id);
        check(row.SellerName=="Invoice Issuer Żółć"&&row.BuyerName=="Invoice Buyer Łódź","Recorded invoice immutable after party profile changes");
        string pdf=Path.Combine(dir,"invoice-check.pdf");await InvoicePdfWriter.WriteAsync(row,pdf,false,CancellationToken.None);
        byte[] bytes=File.ReadAllBytes(pdf);
        check(bytes.Length>1000&&System.Text.Encoding.ASCII.GetString(bytes,0,4)=="%PDF","Generated Polish-language invoice PDF");
        var longer=row with{Lines=Enumerable.Range(1,100).Select(i=>row.Lines[0] with{Position=i,Description="Usługa wielostronicowa "+i}).ToArray()};
        string multi=Path.Combine(dir,"invoice-multipage-check.pdf");await InvoicePdfWriter.WriteAsync(longer,multi,false,CancellationToken.None);
        check(File.Exists(multi)&&new FileInfo(multi).Length>1000,"Long invoice PDF paginates without layout exception");
        try{await InvoicePdfWriter.WriteAsync(row,pdf,false,CancellationToken.None);check(false,"PDF protected overwrite");}
        catch(IOException){check(File.ReadAllBytes(pdf).SequenceEqual(bytes),"PDF refuses unconfirmed overwrite and preserves existing file");}
        try{await service.VoidRecordedAsync(id,"Synthetic correction",false,CancellationToken.None);check(false,"Reject unconfirmed exclusion");}
        catch(CatalogValidationException){check(true,"Exclusion requires explicit external correction confirmation");}
    }

    internal static void VerifyUi(DbContextOptions<AppDbContext> options,Action<bool,string> check)
    {
        var view=new InvoicesView(new InvoiceService(()=>new AppDbContext(options)));
        T C<T>(string name) where T:Control=>view.FindControl<T>(name)!;
        var window=new Window{Width=1100,Height=760,Content=view,ShowActivated=false,ShowInTaskbar=false,Position=new PixelPoint(-10000,-10000),SystemDecorations=SystemDecorations.None};
        void Pump(){Dispatcher.UIThread.RunJobs();Thread.Sleep(10);}
        void Wait(Func<bool> done,string name){var sw=Stopwatch.StartNew();while(!done()&&sw.Elapsed<TimeSpan.FromSeconds(15))Pump();check(done(),name);}
        void Click(string name)=>C<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.Show();window.UpdateLayout();
        try
        {
            Wait(()=>C<TextBlock>("DbStatus").Text=="Connected","Invoices UI connects to disposable database");
            Click("NewButton");Pump();C<DatePicker>("SaleDateInput").SelectedDate=new DateTimeOffset(2027,1,1,0,0,0,TimeSpan.Zero);
            C<ComboBox>("IssuerInput").SelectedItem=C<ComboBox>("IssuerInput").ItemsSource!.Cast<InvoiceParty>().Single(x=>x.Label.Contains("New Seller Name"));
            Wait(()=>C<ComboBox>("ContractInput").ItemsSource!.Cast<InvoiceContractOption>().Count()==1,"Contract dropdown shows only active contracts of selected issuer");
            C<ComboBox>("ContractInput").SelectedIndex=0;
            C<ComboBox>("BuyerInput").SelectedItem=C<ComboBox>("BuyerInput").ItemsSource!.Cast<InvoiceParty>().Single(x=>x.Label=="New Buyer Name");
            var productOptions=C<ComboBox>("ProductInput").ItemsSource!.Cast<InvoiceProductOption>().ToArray();
            C<ComboBox>("ProductInput").SelectedItem=productOptions.Single(x=>x.ProductName=="Usługa internetowa");C<ComboBox>("VatInput").SelectedIndex=0;Pump();Click("AddLineButton");
            C<ComboBox>("ProductInput").SelectedItem=productOptions.Single(x=>x.ProductName=="Projekt graficzny");C<ComboBox>("VatInput").SelectedIndex=4;Pump();Click("AddLineButton");
            Wait(()=>C<ListBox>("LineList").ItemsSource?.Cast<object>().Count()==2,"Invoice UI supports adding multiple product lines");
            Click("SaveDraftButton");Wait(()=>C<TextBlock>("StatusText").Text?.StartsWith("Draft saved.")==true,"Invoice UI saves draft");
            Wait(()=>C<Button>("RecordButton").IsEnabled&&C<Button>("PdfButton").IsEnabled,"Saved draft enables recorded issuance and PDF preview");
            Click("RecordButton");C<TextBox>("ActualNumberInput").Text="UI-TEST-2027";C<ComboBox>("ChannelInput").SelectedIndex=1;C<CheckBox>("ConfirmIssuedInput").IsChecked=true;
            var recordButton=C<Border>("RecordPanel").GetVisualDescendants().OfType<Button>().First(b=>b.Content?.ToString()=="Record invoice");
            recordButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(()=>C<TextBlock>("StatusText").Text?.StartsWith("Already-issued invoice recorded.")==true,"Invoice UI records explicitly confirmed external invoice");
            check(!C<Button>("SaveDraftButton").IsEnabled,"Recorded invoice is read-only");
        }
        finally{window.Close();}
    }
}