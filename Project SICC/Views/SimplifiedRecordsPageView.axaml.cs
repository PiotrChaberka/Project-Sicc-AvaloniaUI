using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Project_SICC.Data;

namespace Project_SICC.Views;

public partial class SimplifiedRecordsPageView : UserControl
{
    private readonly SimplifiedLedgerService _service;
    private LedgerSnapshot? _snapshot;
    private LedgerSaleRow[] _visible=Array.Empty<LedgerSaleRow>();
    private LedgerSaleRow? _selected;
    private LedgerPaymentRow? _payment;
    private CancellationTokenSource? _operation;
    private bool _ready,_attached,_busy,_available,_updating;
    private int? _limitYear;

    public SimplifiedRecordsPageView():this(new SimplifiedLedgerService()){}
    internal SimplifiedRecordsPageView(SimplifiedLedgerService service)
    {
        _service=service;
        InitializeComponent();
        YearInput.Text=DateTime.Today.Year.ToString(CultureInfo.InvariantCulture);
        SaleDateInput.SelectedDate=PaymentDateInput.SelectedDate=DateTimeOffset.Now.Date;
        _ready=true;UpdateButtons();
    }
    private int? SelectedId(ComboBox input)=> (input.SelectedItem as LedgerPartyOption)?.ID is >0 ? ((LedgerPartyOption)input.SelectedItem!).ID : null;
    private bool TryYear(out int year)=>int.TryParse(YearInput.Text,NumberStyles.None,CultureInfo.InvariantCulture,out year)&&LedgerRules.ValidYear(year);
    private static DateOnly Date(DatePicker picker,string label)=>picker.SelectedDate is DateTimeOffset value
        ?DateOnly.FromDateTime(value.Date):throw new CatalogValidationException($"Select {label}.");
    private static DateTimeOffset PickDate(DateOnly date)=>new(date.ToDateTime(TimeOnly.MinValue));

    private async void OnLoaded(object? sender,RoutedEventArgs e)
    {
        if(Design.IsDesignMode||_attached)return;
        _attached=true;await RefreshAsync();
    }
    private void OnUnloaded(object? sender,RoutedEventArgs e){_attached=false;_operation?.Cancel();}
    private async void OnRefreshClick(object? sender,RoutedEventArgs e)=>await RefreshAsync();
    private void OnDismissClick(object? sender,RoutedEventArgs e)=>StatusBanner.IsVisible=false;

    private void StartBusy(CancellationTokenSource cts)
    {
        _operation=cts;_busy=true;UpdateButtons();
    }
    private void EndBusy(CancellationTokenSource cts)
    {
        if(_operation==cts){_operation=null;_busy=false;}
        cts.Dispose();if(_attached)UpdateButtons();
    }
    private void Message(string text,string kind){if(_attached)ModuleUi.Message(StatusBanner,StatusText,text,kind);}
    private async Task RefreshAsync()
    {
        if(_busy||!_attached)return;
        var cts=new CancellationTokenSource(TimeSpan.FromSeconds(35));StartBusy(cts);
        StatusBanner.IsVisible=false;
        try{await ReloadAsync(_selected?.ID,cts.Token);}
        catch(OperationCanceledException){_available=false;Message("Refresh cancelled or timed out.","Warning");}
        catch(Exception){_available=false;Message("Could not load the ledger. Verify the database connection and schema.","Danger");}
        finally{EndBusy(cts);if(_attached)ApplyFilters(true);}
    }

    private async Task ReloadAsync(int? preferredId,CancellationToken ct)
    {
        _available=false; if(_attached)ApplyFilters();
        var snapshot=await _service.LoadAsync(ct);if(!_attached)return;
        _snapshot=snapshot;_available=true;
        var selectedIssuer=SelectedId(ReportIssuer);
        _updating=true;
        var options=new[]{new LedgerPartyOption(0,"All issuers")}.Concat(snapshot.ReportIssuers).ToArray();
        ReportIssuer.ItemsSource=options;ReportIssuer.SelectedItem=options.FirstOrDefault(x=>x.ID==selectedIssuer)??options[0];
        _updating=false;
        var row=snapshot.Sales.FirstOrDefault(x=>x.ID==preferredId);
        if(row is null)ResetEditor();else PopulateEditor(row);
        ApplyFilters(true);
    }

    private void OnFilterChanged(object? sender,TextChangedEventArgs e){if(_ready&&!_updating)ApplyFilters();}
    private void OnSelectionFilterChanged(object? sender,SelectionChangedEventArgs e){if(_ready&&!_updating)ApplyFilters();}
    private void OnVoidFilterChanged(object? sender,RoutedEventArgs e){if(_ready&&!_updating)ApplyFilters();}
    private void ApplyFilters(bool reloadLimit=false)
    {
        if(!_ready)return;
        bool validYear=TryYear(out int year);
        YearError.IsVisible=!validYear;
        if(!_available||_snapshot is null||!validYear)
        {
            _visible=Array.Empty<LedgerSaleRow>();QuarterCards.ItemsSource=Array.Empty<LedgerQuarter>();
            AnnualSummary.Text=_busy?"Loading ledger...":"Ledger not available";
            AnnualDetail.Text="";LimitStatus.Text="";
            if(reloadLimit)_limitYear=null;
        }
        else
        {
            int? issuer=SelectedId(ReportIssuer);
            int? quarter=QuarterInput.SelectedIndex>0?QuarterInput.SelectedIndex:null;
            var limit=_snapshot.Limits.FirstOrDefault(l=>l.Year==year);
            var quarterly=LedgerRules.Summarize(_snapshot.Sales,year,issuer,limit?.Amount);
            QuarterCards.ItemsSource=quarterly;
            AnnualSummary.Text=$"Annual amounts due · all own issuers: {LedgerRules.Pln(quarterly.Sum(q=>q.OperatorDue))}";
            AnnualDetail.Text=$"Selected issuer(s): {LedgerRules.Pln(quarterly.Sum(q=>q.SelectedIssuerDue))} due • {LedgerRules.Pln(quarterly.Sum(q=>q.CashReceived))} received during this year.";
            LimitStatus.Text=limit is null?$"No reference limit configured for {year}. Add a verified year-specific limit below."
                :$"{year} reference: {LedgerRules.Pln(limit.Amount)} / quarter • {limit.Source}";
            if(reloadLimit||_limitYear!=year)
            {
                LimitAmountInput.Text=limit?.Amount.ToString("0.00",CultureInfo.InvariantCulture)??"";
                LimitSourceInput.Text=limit?.Source??"";_limitYear=year;
            }
            _visible=LedgerRules.Filter(_snapshot.Sales,year,quarter,issuer,SearchInput.Text,ShowVoidedInput.IsChecked==true);
        }
        _updating=true;SalesList.ItemsSource=_visible;SalesList.SelectedItem=_visible.FirstOrDefault(r=>r.ID==_selected?.ID);_updating=false;
        LedgerEmpty.IsVisible=_visible.Length==0;
        EmptyMessage.Text=_busy?"Loading...":!_available?"No data loaded. Check the connection and refresh.":!validYear?"Enter a valid year.":"No records match this report.";
        var active=_visible.Where(r=>!r.IsVoided).ToArray();
        ReportSummary.Text=$"{_visible.Length} matching records • {LedgerRules.Pln(active.Sum(r=>r.AmountDue))} due • {LedgerRules.Pln(active.Sum(r=>r.Received))} received on these sales";
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        if(!_ready)return;
        DbStatus.Text=_busy?"Working...":_available?"Connected":"Not connected";
        DbIndicator.Fill=ModuleUi.Brush(_available&&!_busy?"SuccessBrush":"WarningBrush");
        bool usable=_available&&!_busy;
        RefreshButton.IsEnabled=!_busy;
        NewButton.IsEnabled=usable;
        SalesList.IsEnabled=usable;
        ExportButton.IsEnabled=usable&&_visible.Length>0&&TryYear(out _);
        SaveLimitButton.IsEnabled=usable&&TryYear(out _);
        bool edit=usable&&_selected?.IsVoided!=true;
        SaveSaleButton.IsEnabled=edit&&(_selected is not null||(_snapshot?.Issuers.Length>0&&_snapshot?.Buyers.Length>0));
        VoidButton.IsVisible=_selected is {IsVoided:false}; VoidButton.IsEnabled=edit;
        RecordPaymentButton.IsEnabled=edit&&_selected is {IsVoided:false,Outstanding:>0};
        ReverseButton.IsEnabled=edit&&_selected is {IsVoided:false}&&_payment is {IsReversed:false};
        IssuerInput.IsEnabled=BuyerInput.IsEnabled=SaleDateInput.IsEnabled=DueInput.IsEnabled=DescriptionInput.IsEnabled=ReferenceInput.IsEnabled=CorrectionInput.IsEnabled=edit;
    }

    private void OnNewClick(object? sender,RoutedEventArgs e){if(!_busy){ResetEditor();SaleEditor.BringIntoView();}}
    private void ResetEditor()
    {
        _selected=null;_payment=null;_updating=true;SalesList.SelectedItem=null;
        IssuerInput.ItemsSource=_snapshot?.Issuers??Array.Empty<LedgerPartyOption>();
        BuyerInput.ItemsSource=_snapshot?.Buyers??Array.Empty<LedgerPartyOption>();
        IssuerInput.SelectedItem=_snapshot?.Issuers.Length==1?_snapshot.Issuers[0]:null;
        BuyerInput.SelectedItem=null;SaleDateInput.SelectedDate=DateTimeOffset.Now.Date;
        DueInput.Text=DescriptionInput.Text=ReferenceInput.Text=CorrectionInput.Text="";
        EditorTitle.Text="New sale";
        EditorHint.Text=_snapshot?.Issuers.Length==0?"Designate your own Contractor as issuer in Contractor Details first."
            :_snapshot?.Buyers.Length==0?"Add a customer in Clients first.":"Choose a designated issuer and the buyer. This is a manual sales record, not an invoice.";
        CorrectionPanel.IsVisible=VoidPanel.IsVisible=PaymentsPanel.IsVisible=ReversePanel.IsVisible=AuditPanel.IsVisible=false;
        _updating=false;UpdateButtons();
    }

    private void OnSaleSelectionChanged(object? sender,SelectionChangedEventArgs e)
    {
        if(!_ready||_updating||_busy)return;
        if(SalesList.SelectedItem is LedgerSaleRow row){PopulateEditor(row);SaleEditor.BringIntoView();}
    }
    private void PopulateEditor(LedgerSaleRow row)
    {
        _selected=row;_payment=null;_updating=true;
        var issuers=(_snapshot?.Issuers??Array.Empty<LedgerPartyOption>()).ToList();
        if(issuers.All(o=>o.ID!=row.IssuerContractorId))issuers.Add(new LedgerPartyOption(row.IssuerContractorId,row.IssuerName+" (historical)"));
        IssuerInput.ItemsSource=issuers;IssuerInput.SelectedItem=issuers.First(o=>o.ID==row.IssuerContractorId);
        var buyers=(_snapshot?.Buyers??Array.Empty<LedgerPartyOption>()).ToList();
        if(buyers.All(o=>o.ID!=row.BuyerClientId))buyers.Add(new LedgerPartyOption(row.BuyerClientId,row.BuyerName+" (historical)"));
        BuyerInput.ItemsSource=buyers;BuyerInput.SelectedItem=buyers.First(o=>o.ID==row.BuyerClientId);
        SaleDateInput.SelectedDate=PickDate(row.SaleDate);DueInput.Text=row.AmountDue.ToString("0.00",CultureInfo.InvariantCulture);
        DescriptionInput.Text=row.Description;ReferenceInput.Text=row.DocumentReference??"";CorrectionInput.Text="";
        EditorTitle.Text=$"Sale #{row.ID} · {row.Status}";
        EditorHint.Text=row.IsVoided?"Voided historical record; corrections are disabled.":"Provide a correction reason when changing a saved sale. Current details are kept as a historical snapshot.";
        CorrectionPanel.IsVisible=!row.IsVoided;VoidPanel.IsVisible=false;
        AuditPanel.IsVisible=true;AuditList.ItemsSource=_snapshot?.AuditEntries.Where(a=>a.SaleId==row.ID).ToArray()??Array.Empty<LedgerAuditRow>();
        PaymentsPanel.IsVisible=true;PaymentsList.ItemsSource=row.Payments;PaymentsList.SelectedItem=null;
        PaymentTitle.Text=$"Payments · {LedgerRules.Pln(row.Received)} received / {LedgerRules.Pln(row.Outstanding)} outstanding";
        PaymentDateInput.SelectedDate=DateTimeOffset.Now.Date;PaymentAmountInput.Text=PaymentNoteInput.Text="";
        ReversePanel.IsVisible=false;
        _updating=false;UpdateButtons();
    }

    private async Task PerformAsync(Func<CancellationToken,Task<int?>> action,string success)
    {
        if(_busy||!_available||!_attached)return;
        var cts=new CancellationTokenSource(TimeSpan.FromSeconds(35));StartBusy(cts);StatusBanner.IsVisible=false;
        bool saved=false;
        try
        {
            int? selected=await action(cts.Token);saved=true;
            await ReloadAsync(selected,cts.Token);
            Message(success,"Success");
        }
        catch(CatalogValidationException ex){Message(ex.Message,"Warning");}
        catch(OperationCanceledException){Message(saved?"Change saved, but refresh was interrupted. Refresh to see the result.":"Operation interrupted. Refresh to confirm the current ledger state.","Warning");}
        catch(Exception){Message(saved?"Change saved, but refresh failed. Reload the ledger.":"Operation failed. Refresh and retry; no partial change should be retained.","Danger");}
        finally{EndBusy(cts);if(_attached)ApplyFilters();}
    }

    private async void OnSaveSaleClick(object? sender,RoutedEventArgs e)
    {
        try
        {
            int issuer=SelectedId(IssuerInput)??0,buyer=SelectedId(BuyerInput)??0;
            var date=Date(SaleDateInput,"the sale date");decimal due=CatalogRules.ParseMoney(DueInput.Text,"Amount due");
            var id=_selected?.ID;string? description=DescriptionInput.Text,reference=ReferenceInput.Text,reason=CorrectionInput.Text;
            await PerformAsync(async ct=>await _service.SaveSaleAsync(id,issuer,buyer,date,due,description,reference,reason,ct),id.HasValue?"Sale corrected.":"Sale recorded.");
        }
        catch(CatalogValidationException ex){Message(ex.Message,"Warning");}
    }
    private void OnShowVoidClick(object? sender,RoutedEventArgs e){VoidReasonInput.Text="";VoidPanel.IsVisible=true;}
    private void OnCancelVoidClick(object? sender,RoutedEventArgs e)=>VoidPanel.IsVisible=false;
    private async void OnVoidSaleClick(object? sender,RoutedEventArgs e)
    {
        if(_selected is null)return;int id=_selected.ID;string? reason=VoidReasonInput.Text;
        await PerformAsync(async ct=>{await _service.VoidSaleAsync(id,reason,ct);return id;},"Sale voided; history retained.");
    }
    private async void OnAddPaymentClick(object? sender,RoutedEventArgs e)
    {
        if(_selected is null)return;
        try
        {
            int id=_selected.ID;var date=Date(PaymentDateInput,"the payment date");decimal amount=CatalogRules.ParseMoney(PaymentAmountInput.Text,"Payment");
            string? note=PaymentNoteInput.Text;
            await PerformAsync(async ct=>{await _service.AddPaymentAsync(id,date,amount,note,ct);return id;},"Payment recorded.");
        }catch(CatalogValidationException ex){Message(ex.Message,"Warning");}
    }
    private void OnPaymentSelectionChanged(object? sender,SelectionChangedEventArgs e)
    {
        if(_updating)return;_payment=PaymentsList.SelectedItem as LedgerPaymentRow;ReversePanel.IsVisible=false;UpdateButtons();
    }
    private void OnShowReverseClick(object? sender,RoutedEventArgs e){if(_payment is {IsReversed:false}){ReverseReasonInput.Text="";ReversePanel.IsVisible=true;}}
    private void OnCancelReverseClick(object? sender,RoutedEventArgs e)=>ReversePanel.IsVisible=false;
    private async void OnReversePaymentClick(object? sender,RoutedEventArgs e)
    {
        if(_selected is null||_payment is null)return;int id=_selected.ID,payment=_payment.ID;string? reason=ReverseReasonInput.Text;
        await PerformAsync(async ct=>{await _service.ReversePaymentAsync(id,payment,reason,ct);return id;},"Payment reversed; history retained.");
    }
    private async void OnSaveLimitClick(object? sender,RoutedEventArgs e)
    {
        try
        {
            if(!TryYear(out int year))throw new CatalogValidationException("Enter a valid year.");decimal amount=CatalogRules.ParseMoney(LimitAmountInput.Text,"Reference limit");
            string? source=LimitSourceInput.Text;int? selected=_selected?.ID;
            await PerformAsync(async ct=>{await _service.SaveLimitAsync(year,amount,source,ct);return selected;},"Year-specific reference limit saved.");
        }catch(CatalogValidationException ex){Message(ex.Message,"Warning");}
    }

    private async void OnExportClick(object? sender,RoutedEventArgs e)
    {
        if(_busy||!_available||_visible.Length==0||!TryYear(out int year))return;
        var storage=TopLevel.GetTopLevel(this)?.StorageProvider;
        if(storage is null||!storage.CanSave){Message("Local save dialog unavailable.","Warning");return;}
        var rows=LedgerExport.Prepare(_visible.ToArray());var dataset=LedgerExport.Definition;
        var columns=Enumerable.Range(0,dataset.Fields.Length).ToArray();
        bool csv=ExportFormat.SelectedIndex==1;string ext=csv?"csv":"xlsx";
        var issuer=SelectedId(ReportIssuer);string quarter=QuarterInput.SelectedIndex>0?$"_Q{QuarterInput.SelectedIndex}":"";
        string name=$"sicc_sales_{year}{quarter}"+(issuer.HasValue?$"_issuer_{issuer}":"_all_issuers");
        var cts=new CancellationTokenSource();StartBusy(cts);
        try
        {
            var file=await storage.SaveFilePickerAsync(new FilePickerSaveOptions{Title="Export simplified sales records",
                SuggestedFileName=name+"."+ext,DefaultExtension=ext,ShowOverwritePrompt=true,
                FileTypeChoices=new[]{new FilePickerFileType(csv?"CSV":"Excel workbook"){Patterns=new[]{"*."+ext}}}});
            if(file is null)return;
            cts.Token.ThrowIfCancellationRequested();
            string? path=file.TryGetLocalPath();
            if(string.IsNullOrWhiteSpace(path)) {Message("Choose a local file destination.","Warning");return;}
            if(!string.Equals(Path.GetExtension(path),"."+ext,StringComparison.OrdinalIgnoreCase)){Message($"Choose a .{ext} file.","Warning");return;}
            await SpreadsheetFileWriter.WriteAsync(path,dataset,columns,rows,csv,';',File.Exists(path),cts.Token);
            Message($"Exported {rows.Length} filtered records to {Path.GetFileName(path)}.","Success");
        }
        catch(OperationCanceledException){Message("Export cancelled.","Warning");}
        catch(Exception){Message("Export failed. Check destination, format and permissions; no partial file was published.","Danger");}
        finally{EndBusy(cts);}
    }
}
