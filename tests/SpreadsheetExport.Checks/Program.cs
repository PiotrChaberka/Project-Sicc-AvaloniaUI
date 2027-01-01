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
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Project_SICC;
using Project_SICC.Data;
using Project_SICC.Services;
using Project_SICC.ViewModels;
using Project_SICC.Views;
using static Project_SICC.ViewModels.SpreadsheetExportViewModel;

internal sealed class ReviewApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant=ThemeVariant.Dark;
        Styles.Add(new FluentTheme());
        Styles.Add(new StyleInclude(new Uri("avares://Project SICC/")){Source=new Uri("avares://Project SICC/Assets/Icons.axaml")});
        Styles.Add(new StyleInclude(new Uri("avares://Project SICC/")){Source=new Uri("avares://Project SICC/Assets/Styles.axaml")});
        DataTemplates.Add(new ViewLocator());
    }
}

internal static class Program
{
    private static int _passed;
    private static void Check(bool success,string label)
    {
        if(!success)throw new InvalidOperationException("FAIL: "+label);
        Console.WriteLine("PASS: "+label);_passed++;
    }

    [STAThread] public static void Main(string[] args)
    {
        var dir=Path.Combine(Path.GetTempPath(),"sicc-export-check-files-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            VerifyWriters(dir).GetAwaiter().GetResult();
            VerifyTaxRules();
            VerifyBusinessRules();
            LedgerChecks.VerifyRules(Check);
            InvoiceChecks.VerifyRules(Check);
            InvoiceReportChecks.VerifyRules(Check);
            VerifySettingsStore(dir);
            var connection=Environment.GetEnvironmentVariable("SICC_EXPORT_TEST_CONNECTION");
            DbContextOptions<AppDbContext>? options=null;
            SpreadsheetExportService? service=null;
            if (!string.IsNullOrWhiteSpace(connection))
            {
                var cs=new NpgsqlConnectionStringBuilder(connection);
                if(!cs.Database!.StartsWith("sicc_export_check_",StringComparison.Ordinal) || cs.Database.Length<28)
                    throw new InvalidOperationException("Integration tests require a uniquely named disposable sicc_export_check_ database.");
                options=new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(cs.ConnectionString).Options;
                service=new SpreadsheetExportService(()=>new AppDbContext(options));
                // Run async DB setup before Avalonia installs its UI synchronization context.
                VerifyDatabase(options,service).GetAwaiter().GetResult();
            }
            if (service is not null || Environment.GetEnvironmentVariable("SICC_SETTINGS_UI_CHECKS") == "1")
            {
                AppBuilder.Configure<ReviewApp>().UsePlatformDetect().SetupWithoutStarting();
                VerifySettingsUi(dir);
            }
            else Console.WriteLine("SKIP: settings UI check (set SICC_SETTINGS_UI_CHECKS=1 to run without PostgreSQL).");
            if(service is not null && options is not null)
            {
                VerifyUi(service);
                VerifyClientTaxUi(options);
                VerifyBusinessAndIssuerUi(options,service);
                Task.Run(()=>LedgerChecks.VerifyDatabase(options,dir,Check)).GetAwaiter().GetResult();

                Task.Run(()=>InvoiceChecks.VerifyDatabase(options,dir,Check)).GetAwaiter().GetResult();
                InvoiceChecks.VerifyUi(options,Check);
                Task.Run(()=>InvoiceReportChecks.VerifyDatabase(options,dir,Check)).GetAwaiter().GetResult();
                InvoiceReportChecks.VerifyUi(options,Check);
            }
            else Console.WriteLine("SKIP: PostgreSQL and UI checks (SICC_EXPORT_TEST_CONNECTION not provided).");

            Console.WriteLine($"Passed {_passed} checks.");
            // Optional reviewer directory contains exclusively synthetic outputs.
            if(args.Length==1) foreach(var file in Directory.GetFiles(dir))File.Copy(file,Path.Combine(args[0],Path.GetFileName(file)),false);
        }
        finally { Directory.Delete(dir,true); }
    }

    private static void VerifySettingsStore(string dir)
    {
        var path = Path.Combine(dir, "settings-tests", "navigation-preferences.json");
        var store = new NavigationPreferencesStore(path);
        var initial = store.Load();
        Check(initial.Visibility && initial.Warning is null && !File.Exists(path), "Missing settings default to visible optional module without writing");
        Check(store.TrySave(false, out var error) && error is null, "Save hidden preference to isolated file");
        var restarted = new NavigationPreferencesStore(path).Load();
        Check(!restarted.Visibility && restarted.Warning is null, "Hidden preference persists across new instances");
        Check(store.TrySave(true, out _) && new NavigationPreferencesStore(path).Load().Visibility, "Visible preference persists across restart");
        using (var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path)))
            Check(json.RootElement.EnumerateObject().Count() == 1, "Settings persistence contains only the navigation preference");

        File.WriteAllText(path, "{ corrupt");
        var corrupt = store.Load();
        Check(corrupt.Visibility && corrupt.Warning is not null, "Corrupt settings fall back to default with warning");
        Check(store.TrySave(false, out _) && !store.Load().Visibility, "Explicit save recovers corrupted settings");

        var occupied = Path.Combine(dir, "settings-directory-occupied");
        Directory.CreateDirectory(occupied);
        var failing = new NavigationPreferencesStore(occupied);
        Check(!failing.TrySave(false, out var saveError) && saveError is not null, "Failed write reports error without overwriting existing directory");
        Check(!Directory.EnumerateFiles(dir, ".navigation-*.tmp").Any(), "Failed preference save cleans up temporary file");
    }

    private static void VerifySettingsUi(string dir)
    {
        var path = Path.Combine(dir, "settings-ui", "navigation-preferences.json");
        var nav = new MainWindowViewModel(new NavigationPreferencesStore(path));
        Check(nav.Items.Any(i => i.ModelType == typeof(SettingsPageViewModel)), "Settings always appears in navigation");
        Check(nav.Items.Any(i => i.ModelType == typeof(SimplifiedRecordsPageViewModel)), "Optional module visible by default");
        var shell = new MainWindow { DataContext = nav };
        var navList = shell.FindControl<ListBox>("NavList")!;
        Dispatcher.UIThread.RunJobs();
        Check(navList.Items.Count == nav.Items.Count, "Sidebar binds to actual optional page collection");

        var home = (HomePageView)new ViewLocator().Build(nav.CurrentPage)!;
        home.DataContext = nav.CurrentPage;
        Dispatcher.UIThread.RunJobs();
        Check(home.FindControl<Button>("SimplifiedRecordsCard")!.IsVisible, "Home ledger card visible");

        nav.NavigateToSettings();
        var settingsVm = (SettingsPageViewModel)nav.CurrentPage;
        var view = (SettingsPageView)new ViewLocator().Build(settingsVm)!;
        view.DataContext = settingsVm;
        var window = new Window
        {
            Width=800, Height=500, Content=view, ShowActivated=false, ShowInTaskbar=false,
            Position=new PixelPoint(-10000,-10000), SystemDecorations=SystemDecorations.None
        };
        window.Show();
        window.UpdateLayout();
        void Pump(){Dispatcher.UIThread.RunJobs();Thread.Sleep(10);}
        try
        {
            var toggle = view.FindControl<ToggleSwitch>("VisibilityToggle")!;
            var save = view.FindControl<Button>("SaveButton")!;
            var discard = view.FindControl<Button>("ResetButton")!;
            Pump();
            Check(toggle.IsChecked == true && !save.IsEffectivelyEnabled, "Settings toggle reflects stored default; no unsaved changes");
            toggle.IsChecked = false; Pump();
            Check(!settingsVm.ShowUnregisteredActivityTools && save.IsEffectivelyEnabled && nav.ShowUnregisteredActivityTools, "Toggle creates draft without changing navigation");
            discard.Command!.Execute(null); Pump();
            Check(toggle.IsChecked == true && !save.IsEffectivelyEnabled, "Discard restores saved visibility");

            toggle.IsChecked = false; Pump();
            save.Command!.Execute(null); Pump();
            Check(!nav.ShowUnregisteredActivityTools && !nav.Items.Any(i=>i.ModelType == typeof(SimplifiedRecordsPageViewModel)),
                "Saving hidden setting removes sidebar item immediately");
            Check(nav.CurrentPage is SettingsPageViewModel && navList.Items.Count == nav.Items.Count &&
                  !navList.Items.OfType<ListItemTemplate>().Any(i=>i.ModelType == typeof(SimplifiedRecordsPageViewModel)),
                "Actual sidebar updates while Settings remains active");
            Check(!new NavigationPreferencesStore(path).Load().Visibility && settingsVm.StatusMessage.StartsWith("Preference saved"),
                "Settings reports successful persistent save");

            nav.TriggerPane(); Pump();
            Check(!nav.IsPaneOpen && !nav.Items.Any(i=>i.ModelType==typeof(SimplifiedRecordsPageViewModel)), "Collapsed sidebar also excludes hidden module");
            nav.NavigateToSimplifiedRecordsCommand.Execute(null); Pump();
            Check(nav.CurrentPage is HomePageViewModel && nav.SelectedListItem?.ModelType==typeof(HomePageViewModel),
                "Hidden module command safely returns to Home");
            var hiddenHome = (HomePageView)new ViewLocator().Build(nav.CurrentPage)!;
            hiddenHome.DataContext=nav.CurrentPage; Pump();
            Check(!hiddenHome.FindControl<Button>("SimplifiedRecordsCard")!.IsVisible, "Home shortcut hidden");
            var restartNav = new MainWindowViewModel(new NavigationPreferencesStore(path));
            Check(!restartNav.ShowUnregisteredActivityTools && !restartNav.Items.Any(i=>i.ModelType==typeof(SimplifiedRecordsPageViewModel)),
                "Restart navigation honors hidden preference");

            nav.NavigateToSettings();
            var restoredVm=(SettingsPageViewModel)nav.CurrentPage;
            restoredVm.ShowUnregisteredActivityTools=true;
            restoredVm.SaveCommand.Execute(null);Pump();
            Check(nav.Items.Count(i=>i.ModelType==typeof(SimplifiedRecordsPageViewModel))==1, "Showing module again restores one navigation item");
            nav.NavigateToSimplifiedRecords();
            Check(nav.CurrentPage is SimplifiedRecordsPageViewModel &&
                  new ViewLocator().Build(nav.CurrentPage) is SimplifiedRecordsPageView,
                "Optional navigation opens ledger");
            Check(nav.TrySetUnregisteredActivityToolsVisibility(false) is null && nav.CurrentPage is HomePageViewModel,
                "Hiding current optional page safely navigates Home");
            Check(!nav.Items.Any(i=>i.ModelType==typeof(SimplifiedRecordsPageViewModel)), "No stale optional navigation item remains");
            nav.TriggerPane();
            Check(nav.IsPaneOpen && nav.Items.Any(i=>i.ModelType==typeof(SettingsPageViewModel)), "Settings remains accessible in expanded sidebar");

            var failPath=Path.Combine(dir,"settings-ui-occupied");
            Directory.CreateDirectory(failPath);
            var failNav=new MainWindowViewModel(new NavigationPreferencesStore(failPath));
            failNav.NavigateToSettings();
            var failVm=(SettingsPageViewModel)failNav.CurrentPage;
            failVm.ShowUnregisteredActivityTools=false;
            failVm.SaveCommand.Execute(null);
            Check(failVm.IsWarning && failVm.HasChanges && failNav.ShowUnregisteredActivityTools,
                "Failed save retains existing navigation and allows retry");
        }
        finally {window.Close(); shell.Close();}
    }


    private static void VerifyBusinessRules()
    {
        Check(ClientIdentityRules.NormalizeTaxIdentifier("pl 000-000-00-01") == "0000000001", "Polish NIP formatting normalizes without numeric conversion");
        Check(ClientIdentityRules.NormalizeTaxIdentifier("DE-TEST-123") == "DETEST123", "Other tax identifiers retain country letters");
        Check(ClientIdentityRules.NormalizeTaxIdentifier("  ") is null, "Tax identifier remains optional");
        var company = new Client { IsBusiness = true, CompanyName = " Test Buyer ", TaxIdentifier = "PL0000000001",
            Name = " Contact ", Surname = " Test ", PESEL = "unused", Address = " Synthetic ",
            Email = " test@example.invalid ", PhoneNumber = " +48 123 ", BillingAddress = " Invoice address " };
        ClientIdentityRules.NormalizeAndValidate(company);
        Check(company.Name == "Contact" && company.Surname == "Test" && company.PESEL == "" && company.DisplayName == "Test Buyer",
            "Business normalization retains optional contact names but clears personal identifier");
        Check(company.Email=="test@example.invalid" && company.PhoneNumber=="+48 123" && company.InvoiceAddress=="Invoice address",
            "Optional contact and billing details normalized");
        company.BillingAddress=null;
        Check(company.InvoiceAddress=="Synthetic","Invoice address falls back to main address");
        var person = new Client { Name = " Name ", Surname = " Test ", PESEL = "00000000099", Address = "Test",
            CompanyType = "Person", CompanyName = "unused", TaxIdentifier = "unused" };
        ClientIdentityRules.NormalizeAndValidate(person);
        Check(person.CompanyName is null && person.TaxIdentifier is null && person.DisplayName == "Name Test", "Individual normalization retains personal identity path");
        try { ClientIdentityRules.NormalizeAndValidate(new Client { IsBusiness = true, Address = "Test" }); Check(false,"Missing company name rejected"); }
        catch (CatalogValidationException) { Check(true,"Missing company name rejected"); }
    }

    private static void VerifyBusinessAndIssuerUi(DbContextOptions<AppDbContext> options, SpreadsheetExportService exporter)
    {
        var c = new ClientsPageView(()=>new AppDbContext(options));
        var window = new Window{Width=1000,Height=760,Content=c,ShowActivated=false,ShowInTaskbar=false,Position=new PixelPoint(-10000,-10000),SystemDecorations=SystemDecorations.None};
        void Pump(){Dispatcher.UIThread.RunJobs();Thread.Sleep(10);}
        void Wait(Func<bool> done,string name){var sw=Stopwatch.StartNew();while(!done()&&sw.Elapsed<TimeSpan.FromSeconds(15))Pump();Check(done(),name);}
        T C<T>(string name) where T:Control => c.FindControl<T>(name)!;
        void CClick(string name)=>C<Button>(name).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        void FillBusiness(string name,string tax)
        {
            C<CheckBox>("Add_IsBusiness").IsChecked=true;
            C<TextBox>("Add_CompanyName").Text=name;
            C<TextBox>("Add_TaxIdentifier").Text=tax;
            C<TextBox>("Add_Address").Text="Synthetic address";
            Pump();
        }
        int firstId, secondId, issuerId;
        window.Show();window.UpdateLayout();
        try
        {
            FillBusiness("Demo Buyer","PL 000-000-00-01");
            Check(C<StackPanel>("Add_PersonFields").IsVisible && C<StackPanel>("Add_BusinessFields").IsVisible && !C<StackPanel>("Add_PeselPanel").IsVisible,"Business creation retains optional contact names and hides PESEL");
            C<TextBox>("Add_Name").Text="Sample";C<TextBox>("Add_Surname").Text="Contact";C<TextBox>("Add_PESEL").Text="00000000099";
            C<TextBox>("Add_Email").Text="contact@example.invalid";
            C<TextBox>("Add_Phone").Text="+48 123456789";
            C<TextBox>("Add_BillingAddress").Text="Synthetic billing";
            CClick("AddClientButton");Wait(()=>C<TextBlock>("StatusText").Text?.StartsWith("Added Demo Buyer",StringComparison.Ordinal)==true && C<Button>("AddClientButton").IsEnabled,"Create business buyer without personal or optional financial inputs");
            using(var db=new AppDbContext(options))
            {
                var buyer=db.Clients.Single(x=>x.TaxIdentifier=="0000000001");
                firstId=buyer.Id;
                Check(buyer.IsBusiness&&buyer.Name=="Sample"&&buyer.Surname=="Contact"&&buyer.PESEL==""&&buyer.CompanyType==""&&buyer.Revenue==0&&buyer.Tax==0,"Persist business with optional contact but no fictitious personal identifier");
                Check(buyer.Email=="contact@example.invalid"&&buyer.PhoneNumber=="+48 123456789"&&buyer.InvoiceAddress=="Synthetic billing","Business contact details and billing address persist");
            }
            FillBusiness("Demo Buyer","0000000002");CClick("AddClientButton");
            Wait(()=>C<TextBox>("Add_CompanyName").Text==""&&C<Button>("AddClientButton").IsEnabled,"Second company can be saved with empty personal identifiers");
            using(var db=new AppDbContext(options)){secondId=db.Clients.Single(x=>x.TaxIdentifier=="0000000002").Id;}
            FillBusiness("Duplicate Buyer","PL0000000001");CClick("AddClientButton");
            Wait(()=>C<TextBlock>("StatusText").Text?.Contains("tax identifier already exists")==true,"Duplicate normalized NIP rejected");
            using(var db=new AppDbContext(options))Check(db.Clients.Count(x=>x.IsBusiness)==2,"Rejected duplicate did not create a client");

            C<RadioButton>("SearchMode_Business").IsChecked=true;Pump();
            C<TextBox>("Search_Id").Text="PL000-000-00-01";CClick("SearchButton");
            Wait(()=>C<Border>("Search_ResultPanel").IsVisible&&C<TextBlock>("Display_Id").Text==firstId.ToString(),"Lookup exact business NIP");
            Check(C<TextBlock>("Display_FullName").Text=="Demo Buyer" && C<TextBlock>("Display_IdentifierLabel").Text=="NIP / Tax ID" && !C<TextBlock>("Display_Surname").IsVisible,"Business display uses company name and NIP");
            CClick("EditButton");Pump();
            Check(C<CheckBox>("Edit_IsBusiness").IsChecked==true && C<TextBox>("Edit_CompanyName").Text=="Demo Buyer" && C<Grid>("Edit_PersonFields").IsVisible && !C<StackPanel>("Edit_PeselPanel").IsVisible,"Edit loads business and optional contact names, hiding PESEL");
            Check(C<TextBox>("Edit_Name").Text=="Sample"&&C<TextBox>("Edit_Email").Text=="contact@example.invalid"&&C<TextBox>("Edit_BillingAddress").Text=="Synthetic billing","Edit loads stored optional contact fields");
            C<TextBox>("Edit_CompanyName").Text="Demo Buyer A";
            C<TextBox>("Edit_Name").Text="Edited";
            C<TextBox>("Edit_Email").Text="edited@example.invalid";
            CClick("SaveClientButton");
            Wait(()=>C<TextBlock>("Display_FullName").Text=="Demo Buyer A"&&!C<Border>("EditPanel").IsVisible,"Edit business and refresh display");
            Check(C<TextBlock>("Display_ContactName").Text=="Edited Contact"&&C<TextBlock>("Display_Email").Text=="edited@example.invalid"&&C<TextBlock>("Display_BillingAddress").Text=="Synthetic billing","Business summary displays edited contact and billing address");
            C<TextBox>("Search_Id").Text="Demo Buyer";CClick("SearchButton");
            Wait(()=>C<Border>("Search_AmbiguousPanel").IsVisible,"Shared company name presents explicit ambiguity list");
            Check(!C<Border>("Search_ResultPanel").IsVisible && C<ListBox>("Search_Matches").Items.Count==2,"Ambiguous lookup never silently selects first client");
            C<ListBox>("Search_Matches").SelectedItem=C<ListBox>("Search_Matches").Items.OfType<Client>().Single(x=>x.Id==secondId);Pump();
            Check(C<Border>("Search_ResultPanel").IsVisible&&C<TextBlock>("Display_Id").Text==secondId.ToString(),"Choose exact business result by client ID");

            FillBusiness("Delete Temporary Buyer","");CClick("AddClientButton");
            Wait(()=>C<TextBlock>("StatusText").Text?.StartsWith("Added Delete Temporary Buyer",StringComparison.Ordinal)==true && C<Button>("AddClientButton").IsEnabled,"Create business without a tax identifier");
            int temporaryId;
            using(var db=new AppDbContext(options)){var temp=db.Clients.Single(x=>x.CompanyName=="Delete Temporary Buyer");temporaryId=temp.Id;Check(temp.TaxIdentifier is null,"Omitted business tax identifier stays null");}
            C<TextBox>("Search_Id").Text="Delete Temporary Buyer";CClick("SearchButton");
            Wait(()=>C<Border>("Search_ResultPanel").IsVisible&&C<TextBlock>("Display_Id").Text==temporaryId.ToString(),"Find business without a NIP by name");
            CClick("EditButton");Pump();CClick("DeleteClientButton");Pump();
            Check(C<Border>("DeleteConfirmBar").IsVisible,"Business deletion asks for confirmation");
            CClick("ConfirmDeleteButton");
            Wait(()=>C<TextBlock>("StatusText").Text?.StartsWith("Deleted Delete Temporary Buyer",StringComparison.Ordinal)==true,"Confirmed business deletion");
            using(var db=new AppDbContext(options))Check(!db.Clients.Any(x=>x.Id==temporaryId)&&db.Clients.Count(x=>x.IsBusiness)==2,"Only selected business is deleted");

            C<RadioButton>("SearchMode_Pesel").IsChecked=true;Pump();
            C<TextBox>("Search_Id").Text="00000000001";CClick("SearchButton");
            Wait(()=>C<Border>("Search_ResultPanel").IsVisible&&C<TextBlock>("Display_FullName").Text=="Fixture Tax","Existing individual PESEL lookup preserved");
            Check(C<TextBlock>("Display_IdentifierLabel").Text=="PESEL"&&C<TextBlock>("Display_Surname").IsVisible,"Individual display remains unchanged");
        }
        finally{window.Close();}

        var v = new ContractorDetailsView(new ContractorService(()=>new AppDbContext(options)));
        var issuerWindow=new Window{Width=1000,Height=760,Content=v,ShowActivated=false,ShowInTaskbar=false,Position=new PixelPoint(-10000,-10000),SystemDecorations=SystemDecorations.None};
        T V<T>(string name) where T:Control=>v.FindControl<T>(name)!;
        void VClick(string name)=>V<Button>(name).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        issuerWindow.Show();issuerWindow.UpdateLayout();
        try
        {
            Wait(()=>V<TextBlock>("DbStatus").Text=="Connected","Contractor directory loads with issuer field");
            V<CheckBox>("IssuerInput").IsChecked=true;
            V<TextBox>("NameInput").Text="Synthetic Owner";V<TextBox>("CompanyInput").Text="Synthetic Issuer";
            V<TextBox>("EmailInput").Text="issuer@example.invalid";V<TextBox>("PhoneInput").Text="123456789";
            VClick("SaveButton");Wait(()=>V<TextBlock>("StatusText").Text?.StartsWith("Added contractor",StringComparison.Ordinal)==true,"Save explicitly designated own-issuer contractor");
            using(var db=new AppDbContext(options)){var issuer=db.Contractors.Single(x=>x.Company=="Synthetic Issuer");issuerId=issuer.ID;Check(issuer.IsIssuer,"Issuer role persisted");}
            V<ListBox>("DirectoryList").SelectedItem=V<ListBox>("DirectoryList").Items.OfType<Contractor>().Single(x=>x.ID==issuerId);Pump();
            Check(V<CheckBox>("IssuerInput").IsChecked==true,"Editing contractor restores own-issuer designation");
            V<CheckBox>("IssuerInput").IsChecked=false;
            VClick("SaveButton");Wait(()=>V<TextBlock>("StatusText").Text?.StartsWith("Updated contractor",StringComparison.Ordinal)==true,"Unmarking issuer role saves without deleting profile");
            using(var db=new AppDbContext(options))Check(!db.Contractors.Single(x=>x.ID==issuerId).IsIssuer,"Unmarked contractor remains persisted");
            V<ListBox>("DirectoryList").SelectedItem=V<ListBox>("DirectoryList").Items.OfType<Contractor>().Single(x=>x.ID==issuerId);Pump();
            V<CheckBox>("IssuerInput").IsChecked=true;
            VClick("SaveButton");Wait(()=>V<CheckBox>("IssuerInput").IsChecked==false && V<TextBlock>("StatusText").Text?.StartsWith("Updated contractor",StringComparison.Ordinal)==true,"Re-marked issuer and cleared form");
        }
        finally{issuerWindow.Close();}

        var clientExport=exporter.LoadAsync(Datasets[0],new HashSet<int>(),CancellationToken.None);
        Wait(()=>clientExport.IsCompleted,"Load updated client export projection");
        var businessRow=clientExport.GetAwaiter().GetResult().Single(x=>(int)x.Values[0]! ==firstId);
        Check((string?)businessRow.Values[8]=="Business"&&(string?)businessRow.Values[9]=="Demo Buyer A"&&businessRow.Values[10] is null,"Client export has business identity with tax identifier privacy default");
        Check(businessRow.Values[1] is null&&businessRow.Values[2] is null&&businessRow.Values.Skip(11).All(x=>x is null),"Business contact name, email, phone and billing address withheld by default");
        var contactExport=exporter.LoadAsync(Datasets[0],new HashSet<int>{11,12,14},CancellationToken.None);
        Wait(()=>contactExport.IsCompleted,"Load opted-in business contact export");
        var contactRow=contactExport.GetAwaiter().GetResult().Single(x=>(int)x.Values[0]! ==firstId);
        Check((string?)contactRow.Values[11]=="Edited Contact"&&(string?)contactRow.Values[12]=="edited@example.invalid"&&contactRow.Values[13] is null&&(string?)contactRow.Values[14]=="Synthetic billing","Only specifically selected contact fields included");
        var privateExport=exporter.LoadAsync(Datasets[0],new HashSet<int>{10},CancellationToken.None);
        Wait(()=>privateExport.IsCompleted,"Load opted-in NIP projection");
        Check((string?)privateExport.GetAwaiter().GetResult().Single(x=>(int)x.Values[0]! ==firstId).Values[10]=="0000000001","Tax identifier is exported only when selected");
        var roleExport=exporter.LoadAsync(Datasets[1],new HashSet<int>(),CancellationToken.None);
        Wait(()=>roleExport.IsCompleted,"Load contractor issuer role export projection");
        Check((string?)roleExport.GetAwaiter().GetResult().Single(x=>(int)x.Values[0]! ==issuerId).Values[10]=="Own issuer","Contractor export distinguishes own issuer role");
    }


    private static void VerifyTaxRules()
    {
        Check(ClientTaxRules.Resolve(100.50m,true,"19",null)==19.10m,"Default estimate rounds to cents");
        Check(ClientTaxRules.Resolve(100.50m,true,"12,5",null)==12.56m,"Custom comma decimal rate");
        Check(ClientTaxRules.Resolve(100m,false,"99","7,25")==7.25m,"Manual amount independent of rate");
        Check(ClientTaxRules.Resolve(100m,false,null,"0")==0m,"Zero tax accepted");
        Check(CatalogRules.ParseMoney("100,50","Revenue")==100.50m,"Comma decimal not treated as thousands");
        foreach(var invalid in new[]{"-1","101","12,34567","12.5,2"})
        {
            try { ClientTaxRules.Resolve(100m,true,invalid,null); Check(false,"Invalid rate rejected"); }
            catch(CatalogValidationException) { Check(true,"Invalid tax rate rejected"); }
        }
        foreach(var invalid in new[]{"-1","12.345","no amount"})
        {
            try { ClientTaxRules.Resolve(100m,false,null,invalid); Check(false,"Invalid amount rejected"); }
            catch(CatalogValidationException) { Check(true,"Invalid tax amount rejected"); }
        }
    }

    private static void VerifyClientTaxUi(DbContextOptions<AppDbContext> options)
    {
        var v=new ClientsPageView(()=>new AppDbContext(options));
        T C<T>(string name) where T:Control=>v.FindControl<T>(name)!;
        void Click(string name)=>C<Button>(name).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        void Pump(){Dispatcher.UIThread.RunJobs();Thread.Sleep(10);}
        void Wait(Func<bool> done,string name){var sw=Stopwatch.StartNew();while(!done()&&sw.Elapsed<TimeSpan.FromSeconds(15))Pump();Check(done(),name);}
        var window=new Window{Width=1000,Height=760,Content=v,ShowActivated=false,ShowInTaskbar=false,Position=new PixelPoint(-10000,-10000),SystemDecorations=SystemDecorations.None};
        window.Show();window.UpdateLayout();
        try
        {
            C<TextBox>("Add_Revenue").Text="100,50";
            Wait(()=>C<TextBox>("Add_TaxAmount").Text=="19.10","Default rate populates the new tax amount");
            C<TextBox>("Add_TaxRate").Text="12,5";
            Wait(()=>C<TextBox>("Add_TaxAmount").Text=="12.56","Custom rate recalculates new client estimate");
            C<ComboBox>("Add_TaxMode").SelectedIndex=1;
            Check(!C<TextBox>("Add_TaxAmount").IsReadOnly,"Manual amount is editable");
            C<TextBox>("Add_TaxAmount").Text="7,25";C<TextBox>("Add_Revenue").Text="125,50";Pump();
            Check(C<TextBox>("Add_TaxAmount").Text=="7,25","Manual amount is not overwritten by revenue edits");
            C<TextBox>("Add_Name").Text="Fixture";C<TextBox>("Add_Surname").Text="Tax";
            C<TextBox>("Add_PESEL").Text="00000000001";C<TextBox>("Add_Address").Text="Synthetic";C<TextBox>("Add_CompanyType").Text="Test";
            Click("AddClientButton");Wait(()=>C<TextBlock>("StatusText").Text?.StartsWith("Added Fixture",StringComparison.Ordinal)==true,"New manual tax record saves");
            int id;
            using(var db=new AppDbContext(options)){var client=db.Clients.Single(x=>x.PESEL=="00000000001");id=client.Id;Check(client.Revenue==125.50m && client.Tax==7.25m,"Saved record stores exact comma-decimal amount");}
            C<TextBox>("Search_Id").Text=id.ToString(CultureInfo.InvariantCulture);Click("SearchButton");
            Wait(()=>C<Border>("Search_ResultPanel").IsVisible,"Find saved tax record");
            Click("EditButton");Pump();
            Check(C<ComboBox>("Edit_TaxMode").SelectedIndex==1&&decimal.Parse(C<TextBox>("Edit_TaxAmount").Text!,CultureInfo.InvariantCulture)==7.25m,"Existing tax reopened without recalculation");
            C<TextBox>("Edit_Revenue").Text="150,00";Pump();
            Check(decimal.Parse(C<TextBox>("Edit_TaxAmount").Text!,CultureInfo.InvariantCulture)==7.25m,"Editing revenue preserves stored tax");
            C<TextBox>("Edit_TaxAmount").Text="-1";Click("SaveClientButton");
            Wait(()=>C<TextBlock>("StatusText").Text?.Contains("non-negative")==true,"Negative custom tax rejected");
            using(var db=new AppDbContext(options))Check(db.Clients.Single(x=>x.Id==id).Tax==7.25m,"Rejected update preserves tax");
            C<TextBox>("Edit_TaxAmount").Text="9,99";Click("SaveClientButton");
            Wait(()=>!C<Border>("EditPanel").IsVisible,"Custom edited tax saves");
            using(var db=new AppDbContext(options))Check(db.Clients.Single(x=>x.Id==id).Tax==9.99m,"Edited manual tax persists");
            Click("EditButton");Pump();C<ComboBox>("Edit_TaxMode").SelectedIndex=0;
            C<TextBox>("Edit_TaxRate").Text="10";Wait(()=>C<TextBox>("Edit_TaxAmount").Text=="15.00","Edit rate calculates using updated revenue");
            Click("SaveClientButton");Wait(()=>!C<Border>("EditPanel").IsVisible,"Rate-based update saves");
            using(var db=new AppDbContext(options))Check(db.Clients.Single(x=>x.Id==id).Tax==15m,"Rate-based amount persists in same Tax field");
        }
        finally{window.Close();}
    }


    private static async Task VerifyWriters(string dir)
    {
        var dataset=Datasets[0];
        var rows=new[]{new Row(new object?[]{101,"=1+1","Łódź, \"tekst\"\nnowa linia","Sole trader",1250.50m,237.60m,"00123456789","=1+2"})};
        var columns=new[]{0,1,2,4,6,7};
        string csv=Path.Combine(dir,"clients.csv"), xlsx=Path.Combine(dir,"clients.xlsx");
        await SpreadsheetFileWriter.WriteAsync(csv,dataset,columns,rows,true,';',false,CancellationToken.None);
        string text=File.ReadAllText(csv);
        Check(File.ReadAllBytes(csv).Take(3).SequenceEqual(new byte[]{239,187,191}),"CSV UTF-8 BOM");
        Check(text.Contains("ID;Name;Surname;Revenue;PESEL;Address"),"CSV selected columns only");
        Check(text.Contains("'=1+1")&&text.Contains("'=1+2"),"CSV formula neutralisation");
        Check(text.Contains("\"Łódź, \"\"tekst\"\"\nnowa linia\""),"CSV Unicode, quotes and multiline text");
        Check(text.Contains("1250,50")&&text.Contains("00123456789"),"CSV semicolon decimal format and identifier preserved in raw file");
        await SpreadsheetFileWriter.WriteAsync(xlsx,dataset,columns,rows,false,';',false,CancellationToken.None);
        using(var zip=ZipFile.OpenRead(xlsx))
        {
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            using var stream=zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var sheet=XDocument.Load(stream);
            Check(sheet.Descendants(ns+"f").Count()==0,"XLSX stores formula-like strings without formulas");
            var cells=sheet.Descendants(ns+"c").ToDictionary(c=>c.Attribute("r")!.Value);
            Check(cells["D2"].Element(ns+"v")!.Value=="1250.50" && cells["D2"].Attribute("s")!.Value=="3","XLSX monetary value typed as number");
            Check(cells["E2"].Attribute("t")!.Value=="inlineStr" && cells["E2"].Descendants(ns+"t").Single().Value=="00123456789","XLSX identifiers retain leading zeroes");
            Check(sheet.Descendants(ns+"autoFilter").Single().Attribute("ref")!.Value=="A1:F2","XLSX header filter enabled");
        }
        var contract=Datasets[2];
        var contractRows=new[]{new Row(new object?[]{1,"QA-1","Demo Supplier",new DateTime(2026,1,1),new DateTime(2027,1,1),123.45m,"Active",1})};
        await SpreadsheetFileWriter.WriteAsync(Path.Combine(dir,"contracts.xlsx"),contract,new[]{1,3,4,5},contractRows,false,';',false,CancellationToken.None);
        using(var zip=ZipFile.OpenRead(Path.Combine(dir,"contracts.xlsx")))
        using(var stream=zip.GetEntry("xl/worksheets/sheet1.xml")!.Open())
        {
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var cell=XDocument.Load(stream).Descendants(ns+"c").Single(c=>c.Attribute("r")!.Value=="B2");
            Check(cell.Attribute("s")!.Value=="1"&&double.Parse(cell.Element(ns+"v")!.Value,CultureInfo.InvariantCulture)==new DateTime(2026,1,1).ToOADate(),"XLSX date is typed");
        }
        byte[] before=File.ReadAllBytes(csv);
        try{await SpreadsheetFileWriter.WriteAsync(csv,dataset,columns,rows,true,',',false,CancellationToken.None);Check(false,"Overwrite refused");}
        catch(IOException){Check(File.ReadAllBytes(csv).SequenceEqual(before),"Overwrite without consent preserves existing file");}
        await SpreadsheetFileWriter.WriteAsync(csv,dataset,columns,rows,true,',',true,CancellationToken.None);
        Check(File.ReadAllText(csv).Contains("1250.50"),"Explicit overwrite and comma decimal format");
        using var cts=new CancellationTokenSource();cts.Cancel();
        try{await SpreadsheetFileWriter.WriteAsync(Path.Combine(dir,"cancelled.csv"),dataset,columns,rows,true,';',false,cts.Token);Check(false,"Cancellation");}
        catch(OperationCanceledException){Check(!File.Exists(Path.Combine(dir,"cancelled.csv")),"Cancellation leaves no destination file");}
        var malformed=new[]{new Row(new object?[]{1,new string('X',32768),"Demo","",null,null,null,null})};
        try{await SpreadsheetFileWriter.WriteAsync(xlsx,dataset,new[]{1},malformed,false,';',true,CancellationToken.None);Check(false,"Invalid Excel row");}
        catch(InvalidDataException){Check(File.Exists(xlsx)&&!Directory.GetFiles(dir,"*.tmp").Any(),"Failed write preserves existing workbook and removes temporary file");}
        // Representative larger local dataset: verify the export includes all rows,
        // not just the first eight preview records, in both formats.
        var largeRows = Enumerable.Range(1, 25000).Select(i => new Row(new object?[]{i,"Synthetic "+i,"Test","Demo",12.34m,null,null,null})).ToArray();
        var timer=Stopwatch.StartNew();
        var largeCsv=Path.Combine(dir,"large.csv");
        await SpreadsheetFileWriter.WriteAsync(largeCsv,dataset,new[]{0,1,4},largeRows,true,';',false,CancellationToken.None);
        Check(File.ReadLines(largeCsv).Count()==25001,"CSV exports all 25,000 synthetic rows");
        var largeXlsx=Path.Combine(dir,"large.xlsx");
        await SpreadsheetFileWriter.WriteAsync(largeXlsx,dataset,new[]{0,1,4},largeRows,false,';',false,CancellationToken.None);
        using (var zip=ZipFile.OpenRead(largeXlsx))
        using (var stream=zip.GetEntry("xl/worksheets/sheet1.xml")!.Open())
        {
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            Check(XDocument.Load(stream).Descendants(ns+"row").Count()==25001,"XLSX exports all 25,000 synthetic rows");
        }
        Console.WriteLine($"25,000-row file checks completed in {timer.Elapsed.TotalSeconds:F2}s.");

    }

    private static async Task VerifyDatabase(DbContextOptions<AppDbContext> options,SpreadsheetExportService service)
    {
        await using(var db=new AppDbContext(options))
        {
            if(await db.Clients.AnyAsync()||await db.Contractors.AnyAsync()||await db.Contracts.AnyAsync()||await db.Products.AnyAsync()||await db.ContractAuditEntries.AnyAsync())
                throw new InvalidOperationException("Disposable database must be empty.");
            db.Clients.Add(new Client{Name="Test",Surname="Łódź",CompanyType="Demo",Revenue=100.50m,Tax=19.10m,PESEL="00123456789",Address="Synthetic only"});
            var supplier=new Contractor{Name="Contact",Company="Demo Supplier",Email="example@example.invalid",PhoneNumber="SAMPLE",TaxIdentifier="SAMPLE",BillingAddress="Synthetic",City="Kraków",Country="Poland",PostalCode="00123"};
            db.Contractors.Add(supplier);
            db.Products.Add(new Product{Company="Demo Supplier",ProductName="Demo product",SuggestedPrice=12.34m,Comment="=1+1"});
            await db.SaveChangesAsync();
            var date=DateTime.UtcNow.Date;
            var active=new Contract{ContractorID=supplier.ID,ContractNumber="QA-A",StartDate=date.AddDays(-1),EndDate=date.AddDays(10),IsActive=true,Value=50m};
            db.Contracts.AddRange(active,new Contract{ContractorID=supplier.ID,ContractNumber="QA-U",StartDate=date.AddDays(1),EndDate=date.AddDays(12),IsActive=true,Value=100m},
                new Contract{ContractorID=supplier.ID,ContractNumber="QA-X",StartDate=date.AddDays(-10),EndDate=date.AddDays(-1),IsActive=true,Value=12m},
                new Contract{ContractorID=supplier.ID,ContractNumber="QA-R",StartDate=date.AddDays(-2),EndDate=date.AddDays(4),IsActive=false,Value=15m});
            await db.SaveChangesAsync();
            db.ContractAuditEntries.Add(new ContractAuditEntry{ContractID=active.ID,ContractorID=supplier.ID,ContractNumber=active.ContractNumber,EventType="Created",ChangedFields="Synthetic",OccurredAt=DateTime.UtcNow});
            await db.SaveChangesAsync();
        }
        var none=new HashSet<int>();
        var clients=await service.LoadAsync(Datasets[0],none,CancellationToken.None);
        Check(clients.Length==1 && clients[0].Values.Skip(4).Take(4).All(x=>x is null)&&clients[0].Values[10] is null,"Clients exclude private columns by default");
        var opted=await service.LoadAsync(Datasets[0],new HashSet<int>{6},CancellationToken.None);
        Check((string?)opted[0].Values[6]=="00123456789"&&opted[0].Values[4] is null&&opted[0].Values[7] is null,"Client privacy opt-in projects only selected field");
        var suppliers=await service.LoadAsync(Datasets[1],none,CancellationToken.None);
        Check(suppliers.Length==1&&suppliers[0].Values.Skip(5).Take(5).All(x=>x is null),"Contractor defaults exclude billing/contact details");
        var contracts=await service.LoadAsync(Datasets[2],none,CancellationToken.None);
        Check(contracts.Length==4&&contracts.Select(x=>x.Status).Distinct().Count()==4,"Live contract statuses match existing domain rules");
        var history=await service.LoadAsync(Datasets[3],none,CancellationToken.None);
        Check(history.Length==2&&history.All(x=>x.Status is "Expired" or "Archived"),"Contracts history contains only archived/expired");
        Check((await service.LoadAsync(Datasets[4],none,CancellationToken.None)).Length==1,"Contract audit dataset");
        var products=await service.LoadAsync(Datasets[5],none,CancellationToken.None);
        Check(products.Length==1&&(decimal?)products[0].Values[3]==12.34m&&products[0].Values[4] is null,"Product typed price and private comment omitted");
        await using var verify=new AppDbContext(options);
        Check(await verify.Clients.CountAsync()==1&&await verify.Contracts.CountAsync()==4&&await verify.Products.CountAsync()==1,"Export projections did not mutate fixture tables");
    }

    private static void VerifyUi(SpreadsheetExportService service)
    {
        var nav=new MainWindowViewModel(new NavigationPreferencesStore(Path.Combine(Path.GetTempPath(), "sicc-uncreated-test-"+Guid.NewGuid().ToString("N"), "navigation.json")));nav.NavigateToSpreadsheetExport();
        Check(nav.CurrentPage is SpreadsheetExportViewModel&&nav.SelectedListItem?.Label=="Spreadsheet export","Home navigation selects exporter sidebar item");
        Check(AppVersion.Display == $"v{typeof(AppVersion).Assembly.GetName().Version!.ToString(3)}","Version display derives from the project assembly");
        var v=new SpreadsheetExportView(service);
        T C<T>(string name) where T:Control=>v.FindControl<T>(name)!;
        var window=new Window{Width=1000,Height=760,Content=v,ShowActivated=false,ShowInTaskbar=false,Position=new PixelPoint(-10000,-10000),SystemDecorations=SystemDecorations.None};
        void Pump(){Dispatcher.UIThread.RunJobs();Thread.Sleep(10);}
        void Wait(Func<bool> done,string name){var sw=Stopwatch.StartNew();while(!done()&&sw.Elapsed<TimeSpan.FromSeconds(15))Pump();Check(done(),name);}
        window.Show();window.UpdateLayout();
        try
        {
            Wait(()=>C<TextBlock>("PreviewCount").Text=="1 of 1 rows","Live Clients preview loads from isolated PostgreSQL");
            Check(C<Button>("ExportButton").IsEnabled,"A valid live preview enables export");
            C<TextBox>("SearchInput").Text="absent";Wait(()=>C<TextBlock>("PreviewCount").Text=="0 of 1 rows","Search applies to live records");
            Check(!C<Button>("ExportButton").IsEnabled,"Empty filter prevents export");
            C<TextBox>("SearchInput").Text="";Wait(()=>C<Button>("ExportButton").IsEnabled,"Clear search restores export");
            var privateColumn=(CheckBox)C<WrapPanel>("ColumnPanel").Children[6];
            Check(!privateColumn.IsEnabled,"Private client identifier disabled by default");
            C<CheckBox>("SensitiveInput").IsChecked=true;privateColumn.IsChecked=true;
            Wait(()=>C<Button>("ExportButton").IsEnabled&&C<Border>("PrivacyWarning").IsVisible,"Private selection reloads and warns");
            C<CheckBox>("SensitiveInput").IsChecked=false;
            Wait(()=>C<Button>("ExportButton").IsEnabled&&!C<Border>("PrivacyWarning").IsVisible,"Revoking private selection reloads safely");
            C<ComboBox>("DatasetInput").SelectedIndex=2;
            Wait(()=>C<TextBlock>("PreviewCount").Text=="4 of 4 rows","Contract dataset switches to four fixture records");
            C<ComboBox>("StatusInput").SelectedIndex=2;
            Wait(()=>C<TextBlock>("PreviewCount").Text=="1 of 4 rows","Status filter matches one upcoming contract");
            C<DatePicker>("FromInput").SelectedDate=DateTimeOffset.Now.AddDays(10);C<DatePicker>("ToInput").SelectedDate=DateTimeOffset.Now;
            Check(C<TextBlock>("DateError").IsVisible&&!C<Button>("ExportButton").IsEnabled,"Invalid date range blocks export");
            C<ComboBox>("DatasetInput").SelectedIndex=5;
            Wait(()=>C<TextBlock>("PreviewCount").Text=="1 of 1 rows","Products dataset updates filters and preview");
            C<ComboBox>("FormatInput").SelectedIndex=1;
            Check(C<StackPanel>("CsvPanel").IsVisible&&C<TextBlock>("ExtensionText").Text==".csv","CSV controls activate");
            C<TextBox>("FileNameInput").Text="bad:name";Wait(()=>C<TextBlock>("FileNameError").IsVisible,"Unsafe file name blocked");
        }
        finally{window.Close();}
    }
}