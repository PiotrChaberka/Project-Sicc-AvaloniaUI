using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Project_SICC.Data;
using Project_SICC.ViewModels;

namespace Project_SICC.Views;

public partial class SimplifiedRecordsPageView : UserControl
{
    private readonly InvoiceReportService _service;
    private InvoiceReportSnapshot? _snapshot;
    private InvoiceSalesRow[] _visible=Array.Empty<InvoiceSalesRow>();
    private CancellationTokenSource? _operation;
    private bool _ready,_attached,_busy,_available,_updating;

    public SimplifiedRecordsPageView():this(new InvoiceReportService()){}
    internal SimplifiedRecordsPageView(InvoiceReportService service)
    {
        _service=service;InitializeComponent();
        YearInput.Text=DateTime.Today.Year.ToString(CultureInfo.InvariantCulture);
        _ready=true;ApplyFilters();
    }
    private int? IssuerId=>(ReportIssuer.SelectedItem as ReportIssuer)?.ID is >0?((ReportIssuer)ReportIssuer.SelectedItem!).ID:null;
    private bool TryYear(out int year)=>int.TryParse(YearInput.Text,NumberStyles.None,CultureInfo.InvariantCulture,out year)&&LedgerRules.ValidYear(year);
    private void OnInvoicesClick(object? sender,RoutedEventArgs e)
    {
        if((TopLevel.GetTopLevel(this) as Window)?.DataContext is MainWindowViewModel vm)vm.NavigateTo(typeof(InvoicesViewModel));
    }
    private void OnDismissClick(object? sender,RoutedEventArgs e)=>StatusBanner.IsVisible=false;
    private void Message(string text,string kind){if(_attached)ModuleUi.Message(StatusBanner,StatusText,text,kind);}
    private async void OnLoaded(object? sender,RoutedEventArgs e){if(Design.IsDesignMode||_attached)return;_attached=true;await RefreshAsync();}
    private void OnUnloaded(object? sender,RoutedEventArgs e){_attached=false;_operation?.Cancel();}
    private async void OnRefreshClick(object? sender,RoutedEventArgs e)=>await RefreshAsync();
    private async Task RefreshAsync()
    {
        if(_busy||!_attached)return;
        var cts=new CancellationTokenSource(TimeSpan.FromSeconds(35));_operation=cts;_busy=true;_available=false;ApplyFilters();
        try
        {
            var snapshot=await _service.LoadAsync(cts.Token);if(!_attached)return;
            int? previous=IssuerId;bool first=_snapshot is null;_snapshot=snapshot;_available=true;
            _updating=true;
            var options=new[]{new ReportIssuer(0,"All issuers",null)}.Concat(snapshot.Issuers).ToArray();
            ReportIssuer.ItemsSource=options;
            ReportIssuer.SelectedItem=options.FirstOrDefault(x=>x.ID==previous)??
                (first&&snapshot.Issuers.Length==1?snapshot.Issuers[0]:options[0]);
            _updating=false;
            LegacyList.ItemsSource=snapshot.Legacy;LegacyPanel.IsVisible=snapshot.Legacy.Length>0;
            int unmatched=snapshot.Legacy.Count(x=>!x.IsVoided&&!x.Reconciled);
            LegacyStatus.Text=$"{snapshot.Legacy.Length} archived manual records; {unmatched} unreconciled. None is independently added to invoice totals.";
        }
        catch(OperationCanceledException){Message("Refresh cancelled or timed out.","Warning");}
        catch(Exception){Message("Could not load invoice revenue. Verify the PostgreSQL connection and migration.","Danger");}
        finally{_operation=null;_busy=false;cts.Dispose();if(_attached)ApplyFilters();}
    }
    private void OnFilterChanged(object? sender,TextChangedEventArgs e){if(_ready&&!_updating)ApplyFilters();}
    private void OnSelectionFilterChanged(object? sender,SelectionChangedEventArgs e){if(_ready&&!_updating)ApplyFilters();}
    private void ApplyFilters()
    {
        if(!_ready)return;
        bool valid=TryYear(out int year);YearError.IsVisible=!valid;
        if(!_available||_snapshot is null||!valid)
        {
            _visible=Array.Empty<InvoiceSalesRow>();QuarterCards.ItemsSource=Array.Empty<InvoiceQuarter>();
            AnnualSummary.Text=_busy?"Loading invoice revenue...":"Revenue not available";AnnualDetail.Text=LimitStatus.Text="";
            VatNotice.IsVisible=false;
            if(!_available)LegacyPanel.IsVisible=false;
        }
        else
        {
            int? issuer=IssuerId;int? quarter=QuarterInput.SelectedIndex>0?QuarterInput.SelectedIndex:null;
            var profile=ReportIssuer.SelectedItem as ReportIssuer;
            var reference=issuer.HasValue?IssuerLimitRules.Get(profile?.LimitsJson,year):new IssuerLimitReference(null,"Select an issuer for its year-specific limit.",false);
            var official=IssuerLimitRules.Official(year);
            var quarters=InvoiceReportRules.Summarize(_snapshot.Sales,year,issuer,reference.Amount,official.Amount);
            QuarterCards.ItemsSource=quarters;
            AnnualSummary.Text=$"Annual invoice gross · {(issuer.HasValue?profile!.Label:"all issuers")}: {LedgerRules.Pln(quarters.Sum(q=>q.SelectedGross))}";
            AnnualDetail.Text=$"{quarters.Sum(q=>q.Count)} recorded invoice(s) · all own issuers {LedgerRules.Pln(quarters.Sum(q=>q.OperatorGross))}";
            LimitStatus.Text=issuer.HasValue?(reference.Amount.HasValue?
                $"{year} issuer limit: {LedgerRules.Pln(reference.Amount.Value)} / quarter · {reference.Source}":reference.Source):
                "Choose an issuer to compare its configured limit. All-issuer statutory reference remains visible below.";
            _visible=InvoiceReportRules.Filter(_snapshot.Sales,year,quarter,issuer,SearchInput.Text);
            VatNotice.IsVisible=_snapshot.Sales.Any(x=>x.SaleDate.Year==year&&(!issuer.HasValue||x.IssuerId==issuer)&&x.TotalVat>0);
            LegacyPanel.IsVisible=_snapshot.Legacy.Length>0;
        }
        SalesList.ItemsSource=_visible;LedgerEmpty.IsVisible=_visible.Length==0;
        EmptyMessage.Text=_busy?"Loading...":!_available?"Invoice database unavailable. Refresh to retry.":!valid?"Enter a valid calendar year.":"No recorded invoices match this report.";
        ReportSummary.Text=$"{_visible.Length} matching invoices · {LedgerRules.Pln(_visible.Sum(x=>x.Gross))} gross due";
        UpdateButtons();
    }
    private void UpdateButtons()
    {
        DbStatus.Text=_busy?"Working...":_available?"Connected":"Not connected";
        DbIndicator.Fill=ModuleUi.Brush(_available&&!_busy?"SuccessBrush":"WarningBrush");
        RefreshButton.IsEnabled=!_busy;ExportButton.IsEnabled=_available&&!_busy&&_visible.Length>0&&TryYear(out _);
    }
    private async void OnExportClick(object? sender,RoutedEventArgs e)
    {
        if(_busy||!_available||_visible.Length==0||!TryYear(out int year))return;
        var provider=TopLevel.GetTopLevel(this)?.StorageProvider;
        if(provider is null||!provider.CanSave){Message("Local save dialog unavailable.","Warning");return;}
        var rows=InvoiceReportExport.Prepare(_visible.ToArray());var dataset=InvoiceReportExport.Definition;var cols=Enumerable.Range(0,dataset.Fields.Length).ToArray();
        bool csv=ExportFormat.SelectedIndex==1;string ext=csv?"csv":"xlsx";int? issuer=IssuerId;
        string quarter=QuarterInput.SelectedIndex>0?$"_Q{QuarterInput.SelectedIndex}":"";
        string name=$"sicc_invoice_revenue_{year}{quarter}"+(issuer.HasValue?$"_issuer_{issuer}":"_all_issuers");
        var cts=new CancellationTokenSource();_operation=cts;_busy=true;UpdateButtons();
        try
        {
            var file=await provider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
            {
                Title="Export invoice-derived sales records",SuggestedFileName=name+"."+ext,DefaultExtension=ext,ShowOverwritePrompt=true,
                FileTypeChoices=new[]{new FilePickerFileType(csv?"CSV":"Excel workbook"){Patterns=new[]{"*."+ext}}}
            });
            if(file is null)return;cts.Token.ThrowIfCancellationRequested();
            string? path=file.TryGetLocalPath();if(string.IsNullOrWhiteSpace(path)){Message("Choose a local file destination.","Warning");return;}
            await SpreadsheetFileWriter.WriteAsync(path,dataset,cols,rows,csv,';',File.Exists(path),cts.Token);
            Message($"Exported {rows.Length} recorded invoices to {Path.GetFileName(path)}.","Success");
        }
        catch(OperationCanceledException){Message("Export cancelled.","Warning");}
        catch(Exception){Message("Export failed. Check destination, format and permissions.","Danger");}
        finally{_operation=null;_busy=false;cts.Dispose();if(_attached)UpdateButtons();}
    }
}
