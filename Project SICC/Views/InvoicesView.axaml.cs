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

public partial class InvoicesView : UserControl
{
    private readonly InvoiceService _service;
    private InvoiceWorkspace? _data;
    private InvoiceRow? _selected;
    private readonly List<InvoiceLineInput> _lines=new();
    private int? _lineIndex;
    private bool _ready,_updating,_attached,_busy,_available,_dirty;
    private CancellationTokenSource? _operation;

    public InvoicesView():this(new InvoiceService()){}
    internal InvoicesView(InvoiceService service)
    {
        _service=service;InitializeComponent();
        // Changes to the saved draft must be committed before recording or PDF export.
        foreach(var box in new[]{InvoiceNumberInput,NotesInput})box.TextChanged+=(_,_)=>MarkDirty();
        foreach(var box in new[]{IssuerInput,ContractInput,BuyerInput,LegacyInput})box.SelectionChanged+=(_,_)=>MarkDirty();
        foreach(var picker in new[]{SaleDateInput,IssueDateInput,DueDateInput})picker.SelectedDateChanged+=(_,_)=>MarkDirty();
        _ready=true;ResetEditor();
    }
    private void MarkDirty(){if(!_ready||_updating)return;UpdateButtons();}
    private bool DraftChanged()
    {
        if(_selected is not {IsDraft:true} r)return false;
        DateOnly? sale=SaleDateInput.SelectedDate.HasValue?DateOnly.FromDateTime(SaleDateInput.SelectedDate.Value.Date):null;
        DateOnly? issue=IssueDateInput.SelectedDate.HasValue?DateOnly.FromDateTime(IssueDateInput.SelectedDate.Value.Date):null;
        DateOnly? due=DueDateInput.SelectedDate.HasValue?DateOnly.FromDateTime(DueDateInput.SelectedDate.Value.Date):null;
        return Party(IssuerInput)!=r.IssuerId||Contract(ContractInput)!=r.ContractId||Party(BuyerInput)!=r.BuyerId||
            (LegacyInput.SelectedItem as LegacySaleOption)?.ID!=r.LegacySaleId||sale!=r.SaleDate||issue!=r.IssueDate||due!=r.PaymentDueDate||
            (InvoiceNumberInput.Text?.Trim()??"")!=(r.InvoiceNumber??"")||(NotesInput.Text?.Trim()??"")!=(r.Notes??"")||
            !_lines.SequenceEqual(r.Lines.Select(x=>new InvoiceLineInput(x.ProductId,x.Description,x.Unit,x.Quantity,x.UnitNet,x.VatCode)));
    }
    private static DateOnly Date(DatePicker p,string name)=>p.SelectedDate is DateTimeOffset value?DateOnly.FromDateTime(value.Date):throw new CatalogValidationException($"Select {name}.");
    private static DateTimeOffset Pick(DateOnly d)=>new(d.ToDateTime(TimeOnly.MinValue));
    private static int Party(ComboBox c)=>(c.SelectedItem as InvoiceParty)?.ID??0;
    private static int Contract(ComboBox c)=>(c.SelectedItem as InvoiceContractOption)?.ID??0;
    private void OnBackClick(object? sender,RoutedEventArgs e)=>ModuleUi.Back(this);
    private void OnDismissClick(object? sender,RoutedEventArgs e)=>StatusBanner.IsVisible=false;
    private async void OnLoaded(object? sender,RoutedEventArgs e){if(Design.IsDesignMode||_attached)return;_attached=true;await RefreshAsync();}
    private void OnUnloaded(object? sender,RoutedEventArgs e){_attached=false;_operation?.Cancel();}
    private async void OnRefreshClick(object? sender,RoutedEventArgs e)=>await RefreshAsync();
    private void Message(string text,string kind){if(_attached)ModuleUi.Message(StatusBanner,StatusText,text,kind);}

    private void Start(CancellationTokenSource cts){_operation=cts;_busy=true;UpdateButtons();}
    private void Finish(CancellationTokenSource cts){if(_operation==cts){_operation=null;_busy=false;}cts.Dispose();if(_attached)UpdateButtons();}
    private async Task RefreshAsync()
    {
        if(_busy||!_attached)return;var cts=new CancellationTokenSource(TimeSpan.FromSeconds(35));Start(cts);
        StatusBanner.IsVisible=false;
        try{await ReloadAsync(_selected?.ID,cts.Token);}
        catch(OperationCanceledException){_available=false;Message("Refresh cancelled or timed out.","Warning");}
        catch(Exception){_available=false;Message("Could not load invoices. Check PostgreSQL and schema.","Danger");}
        finally{Finish(cts);if(_attached)ApplyFilter();}
    }
    private async Task ReloadAsync(int? preferred,CancellationToken ct)
    {
        _available=false;ApplyFilter();
        var data=await _service.LoadAsync(ct);if(!_attached)return;
        _data=data;_available=true;
        var row=data.Invoices.FirstOrDefault(x=>x.ID==preferred);
        if(row is null)ResetEditor();else Populate(row);
        ApplyFilter();
    }

    private void OnFilterChanged(object? sender,TextChangedEventArgs e){if(_ready&&!_updating)ApplyFilter();}
    private void OnStatusFilterChanged(object? sender,SelectionChangedEventArgs e){if(_ready&&!_updating)ApplyFilter();}
    private void ApplyFilter()
    {
        if(!_ready)return;
        string search=SearchInput.Text?.Trim()??"";
        string? status=StatusFilter.SelectedIndex switch{1=>InvoiceRules.Draft,2=>InvoiceRules.Recorded,3=>InvoiceRules.Voided,_=>null};
        var rows=(!_available||_data is null?Array.Empty<InvoiceRow>():_data.Invoices)
            .Where(x=>(status is null||x.Status==status)&&(search.Length==0||
                new[]{x.NumberText,x.SellerName,x.BuyerName,x.ContractNumber,x.ID.ToString()}.Any(s=>s.Contains(search,StringComparison.OrdinalIgnoreCase))||
                x.Lines.Any(l=>l.Description.Contains(search,StringComparison.OrdinalIgnoreCase)))).ToArray();
        _updating=true;InvoiceList.ItemsSource=rows;InvoiceList.SelectedItem=rows.FirstOrDefault(x=>x.ID==_selected?.ID);_updating=false;
        EmptyPanel.IsVisible=rows.Length==0;EmptyMessage.Text=_busy?"Loading...":!_available?"Database unavailable. Refresh to retry.":"No matching invoices.";
        RegisterCount.Text=$"{rows.Length} records · {rows.Count(x=>x.IsRecorded)} confirmed issued · {rows.Count(x=>x.IsDraft)} drafts";
        UpdateButtons();
    }
    private bool Editable=>_available&&!_busy&&(_selected?.IsDraft??true);
    private void UpdateButtons()
    {
        if(!_ready)return;
        if(!_updating)_dirty=DraftChanged();
        DbStatus.Text=_busy?"Working...":_available?"Connected":"Not connected";
        DbIndicator.Fill=ModuleUi.Brush(_available&&!_busy?"SuccessBrush":"WarningBrush");
        bool usable=_available&&!_busy;
        RefreshButton.IsEnabled=!_busy;NewButton.IsEnabled=usable;InvoiceList.IsEnabled=usable;
        EditorFields.IsEnabled=Editable;LineList.IsEnabled=usable;
        AddLineButton.IsEnabled=Editable;RemoveLineButton.IsEnabled=Editable&&_lineIndex.HasValue;
        SaveDraftButton.IsEnabled=Editable&&_data?.Issuers.Length>0&&_data?.Buyers.Length>0&&_lines.Count>0;
        RecordButton.IsEnabled=usable&&_selected is {IsDraft:true}&&!_dirty;
        PdfButton.IsEnabled=usable&&_selected is not null&&!_dirty;
        DeleteVoidButton.IsEnabled=usable&&_selected is not null&&_selected.Status!=InvoiceRules.Voided;
        DeleteVoidButton.Content=_selected is {IsRecorded:true}?"Exclude local record":"Delete draft";
        if(_dirty)RecordPanel.IsVisible=false;
    }

    private void OnNewClick(object? sender,RoutedEventArgs e){if(!_busy){ResetEditor();EditorCard.BringIntoView();}}
    private void ResetEditor()
    {
        _updating=true;_selected=null;InvoiceList.SelectedItem=null;_lines.Clear();_lineIndex=null;
        IssuerInput.ItemsSource=_data?.Issuers??Array.Empty<InvoiceParty>();BuyerInput.ItemsSource=_data?.Buyers??Array.Empty<InvoiceParty>();
        IssuerInput.SelectedItem=_data?.Issuers.Length==1?_data.Issuers[0]:null;BuyerInput.SelectedItem=null;
        SaleDateInput.SelectedDate=IssueDateInput.SelectedDate=DateTimeOffset.Now.Date;DueDateInput.SelectedDate=null;
        InvoiceNumberInput.Text=NotesInput.Text="";LegacyInput.SelectedItem=null;
        UpdateLegacyList(null);
        ProductInput.ItemsSource=_data?.Products??Array.Empty<InvoiceProductOption>();
        UpdateContracts(0);ResetLineEditor();UpdateAmounts();
        EditorTitle.Text="New invoice draft";
        EditorHint.Text=_data?.Issuers.Length==0?"Designate your own Contractor as issuer in Contractor Details first.":
            "Select an issuer, a contract active on the sale date, a buyer and one or more products.";
        RecordPanel.IsVisible=DeleteVoidPanel.IsVisible=false;
        _updating=false;_dirty=false;UpdateButtons();
    }

    private void OnInvoiceSelected(object? sender,SelectionChangedEventArgs e)
    {
        if(!_ready||_updating||_busy)return;
        if(InvoiceList.SelectedItem is InvoiceRow row){Populate(row);EditorCard.BringIntoView();}
    }
    private void Populate(InvoiceRow row)
    {
        _updating=true;_selected=row;_lines.Clear();_lines.AddRange(row.Lines.Select(x=>new InvoiceLineInput(x.ProductId,x.Description,x.Unit,x.Quantity,x.UnitNet,x.VatCode)));
        var issuers=(_data?.Issuers??Array.Empty<InvoiceParty>()).ToList();
        if(issuers.All(x=>x.ID!=row.IssuerId))issuers.Add(new InvoiceParty(row.IssuerId,row.SellerName+" (historical)"));
        IssuerInput.ItemsSource=issuers;IssuerInput.SelectedItem=issuers.First(x=>x.ID==row.IssuerId);
        var buyers=(_data?.Buyers??Array.Empty<InvoiceParty>()).ToList();
        if(buyers.All(x=>x.ID!=row.BuyerId))buyers.Add(new InvoiceParty(row.BuyerId,row.BuyerName+" (historical)"));
        BuyerInput.ItemsSource=buyers;BuyerInput.SelectedItem=buyers.First(x=>x.ID==row.BuyerId);
        SaleDateInput.SelectedDate=Pick(row.SaleDate);IssueDateInput.SelectedDate=Pick(row.IssueDate);
        DueDateInput.SelectedDate=row.PaymentDueDate.HasValue?Pick(row.PaymentDueDate.Value):null;
        InvoiceNumberInput.Text=row.InvoiceNumber??"";NotesInput.Text=row.Notes??"";
        UpdateContracts(row.ContractId);UpdateLegacyList(row.LegacySaleId);
        ProductInput.ItemsSource=_data?.Products??Array.Empty<InvoiceProductOption>();ResetLineEditor();UpdateAmounts();
        EditorTitle.Text=$"{row.NumberText} · {row.Status}";
        EditorHint.Text=row.IsDraft?"Save changes before recording an issued invoice or exporting the PDF preview.":
            row.IsRecorded?$"Recorded through {row.IssueChannel}. Frozen invoice values; SICC does not issue through KSeF.":
                $"Excluded local record: {row.VoidReason}. Historical invoice data retained.";
        RecordPanel.IsVisible=DeleteVoidPanel.IsVisible=false;
        _updating=false;_dirty=false;UpdateButtons();
    }

    private void UpdateContracts(int preferred)
    {
        int issuer=Party(IssuerInput);DateOnly? date=SaleDateInput.SelectedDate.HasValue?DateOnly.FromDateTime(SaleDateInput.SelectedDate.Value.Date):null;
        var options=(_data?.Contracts??Array.Empty<InvoiceContractOption>()).Where(x=>x.IssuerId==issuer&&date.HasValue&&x.ActiveOn(date.Value)).ToList();
        if(_selected is {IsDraft:false} row&&preferred==row.ContractId&&options.All(x=>x.ID!=preferred))
        {
            var historical=_data?.Contracts.FirstOrDefault(x=>x.ID==preferred);
            if(historical is not null)options.Add(historical);
        }
        ContractInput.ItemsSource=options;ContractInput.SelectedItem=options.FirstOrDefault(x=>x.ID==preferred);
        ContractHint.Text=issuer==0?"Select issuer first.":options.Count==0?"No contract active on this sale date.":"Only contracts belonging to the selected issuer are available.";
    }
    private void OnIssuerChanged(object? sender,SelectionChangedEventArgs e)
    {if(_ready&&!_updating){int selected=Contract(ContractInput);_updating=true;UpdateContracts(selected);_updating=false;MarkDirty();}}
    private void OnSaleDateChanged(object? sender,DatePickerSelectedValueChangedEventArgs e)
    {if(_ready&&!_updating){int selected=Contract(ContractInput);_updating=true;UpdateContracts(selected);_updating=false;MarkDirty();}}

    private void UpdateLegacyList(int? selected)
    {
        var used=(_data?.Invoices??Array.Empty<InvoiceRow>()).Where(x=>x.Status!=InvoiceRules.Voided&&x.ID!=_selected?.ID&&x.LegacySaleId.HasValue)
            .Select(x=>x.LegacySaleId!.Value).ToHashSet();
        var options=(_data?.LegacySales??Array.Empty<LegacySaleOption>()).Where(x=>!used.Contains(x.ID)||x.ID==selected).ToArray();
        LegacyInput.ItemsSource=options;LegacyInput.SelectedItem=options.FirstOrDefault(x=>x.ID==selected);LegacyExpander.IsVisible=options.Length>0;
    }
    private void OnClearLegacyClick(object? sender,RoutedEventArgs e)=>LegacyInput.SelectedItem=null;

    private void ResetLineEditor()
    {
        bool old=_updating;_updating=true;_lineIndex=null;LineList.SelectedItem=null;ProductInput.SelectedItem=null;
        LineDescriptionInput.Text=PriceInput.Text="";QuantityInput.Text="1";UnitInput.Text="szt.";VatInput.SelectedIndex=-1;
        AddLineButton.Content="+ Add product line";_updating=old;UpdateButtons();
    }
    private void OnProductChanged(object? sender,SelectionChangedEventArgs e)
    {
        if(!_ready||_updating)return;
        if(ProductInput.SelectedItem is InvoiceProductOption product)
        {
            LineDescriptionInput.Text=product.ProductName;PriceInput.Text=product.SuggestedPrice.ToString("0.00",CultureInfo.InvariantCulture);
        }
    }
    private void OnLineSelected(object? sender,SelectionChangedEventArgs e)
    {
        if(!_ready||_updating||!Editable)return;
        if(LineList.SelectedItem is InvoiceLineRow row)
        {
            int index=row.Position-1;if(index<0||index>=_lines.Count)return;_lineIndex=index;
            var line=_lines[index];_updating=true;
            ProductInput.SelectedItem=(_data?.Products??Array.Empty<InvoiceProductOption>()).FirstOrDefault(p=>p.ID==line.ProductId);
            LineDescriptionInput.Text=line.Description;UnitInput.Text=line.Unit;QuantityInput.Text=line.Quantity.ToString("0.####",CultureInfo.InvariantCulture);
            PriceInput.Text=line.UnitNet.ToString("0.00",CultureInfo.InvariantCulture);VatInput.SelectedIndex=Array.IndexOf(InvoiceRules.VatCodes,line.VatCode);
            AddLineButton.Content="Update selected line";_updating=false;UpdateButtons();
        }
    }
    private void OnClearLineClick(object? sender,RoutedEventArgs e)=>ResetLineEditor();
    private void OnAddLineClick(object? sender,RoutedEventArgs e)
    {
        if(!Editable)return;
        try
        {
            int product=(ProductInput.SelectedItem as InvoiceProductOption)?.ID??0;
            if(VatInput.SelectedIndex<0)throw new CatalogValidationException("Select the applicable VAT code; the client income-tax estimate is not VAT.");
            var line=new InvoiceLineInput(product,LineDescriptionInput.Text?.Trim()??"",UnitInput.Text?.Trim()??"",
                InvoiceRules.ParseQuantity(QuantityInput.Text),CatalogRules.ParseMoney(PriceInput.Text,"Unit net price"),InvoiceRules.VatCodes[VatInput.SelectedIndex]);
            _=InvoiceRules.Calculate(line);
            if(_lineIndex.HasValue)_lines[_lineIndex.Value]=line;
            else{if(_lines.Count>=250)throw new CatalogValidationException("Maximum 250 invoice lines.");_lines.Add(line);}
            ResetLineEditor();UpdateAmounts();MarkDirty();
        }catch(CatalogValidationException ex){Message(ex.Message,"Warning");}
    }
    private void OnRemoveLineClick(object? sender,RoutedEventArgs e)
    {
        if(!Editable||!_lineIndex.HasValue)return;_lines.RemoveAt(_lineIndex.Value);ResetLineEditor();UpdateAmounts();MarkDirty();
    }
    private void UpdateAmounts()
    {
        bool old=_updating;_updating=true;
        var items=_lines.Select((x,i)=>{var a=InvoiceRules.Calculate(x);return new InvoiceLineRow(0,x.ProductId,i+1,x.Description,x.Unit,x.Quantity,x.UnitNet,x.VatCode,a.Net,a.Vat,a.Gross);}).ToArray();
        LineList.ItemsSource=items;NetTotal.Text=LedgerRules.Pln(items.Sum(x=>x.Net));VatTotal.Text=LedgerRules.Pln(items.Sum(x=>x.Vat));GrossTotal.Text=LedgerRules.Pln(items.Sum(x=>x.Gross));
        _updating=old;UpdateButtons();
    }

    private async Task PerformAsync(Func<CancellationToken,Task<int?>> action,string success)
    {
        if(_busy||!_available||!_attached)return;var cts=new CancellationTokenSource(TimeSpan.FromSeconds(35));Start(cts);StatusBanner.IsVisible=false;bool saved=false;
        try{var selected=await action(cts.Token);saved=true;await ReloadAsync(selected,cts.Token);Message(success,"Success");}
        catch(CatalogValidationException ex){Message(ex.Message,"Warning");}
        catch(OperationCanceledException){Message(saved?"Change saved; refresh interrupted.":"Operation interrupted. Refresh to confirm the result.","Warning");}
        catch(Exception){Message(saved?"Change saved, but refresh failed.":"The operation failed. Refresh and retry.","Danger");}
        finally{Finish(cts);if(_attached)ApplyFilter();}
    }
    private async void OnSaveDraftClick(object? sender,RoutedEventArgs e)
    {
        if(!Editable)return;
        try
        {
            var input=new InvoiceDraftInput(Party(IssuerInput),Contract(ContractInput),Party(BuyerInput),(LegacyInput.SelectedItem as LegacySaleOption)?.ID,
                Date(SaleDateInput,"sale date"),Date(IssueDateInput,"issue date"),DueDateInput.SelectedDate.HasValue?Date(DueDateInput,"payment due date"):null,
                InvoiceNumberInput.Text,NotesInput.Text,_lines.ToArray());
            int? id=_selected?.ID;
            await PerformAsync(async ct=>await _service.SaveDraftAsync(id,input,ct),"Draft saved. It does not count towards revenue until recorded as issued.");
        }catch(CatalogValidationException ex){Message(ex.Message,"Warning");}
    }
    private void OnShowRecordClick(object? sender,RoutedEventArgs e)
    {
        if(_selected is not {IsDraft:true}||_dirty)return;
        ActualNumberInput.Text=_selected.InvoiceNumber??"";ChannelInput.SelectedIndex=0;KsefInput.Text="";ConfirmIssuedInput.IsChecked=false;
        DeleteVoidPanel.IsVisible=false;RecordPanel.IsVisible=true;
    }
    private void OnCancelRecordClick(object? sender,RoutedEventArgs e)=>RecordPanel.IsVisible=false;
    private void OnChannelChanged(object? sender,SelectionChangedEventArgs e){if(_ready)KsefInput.IsVisible=ChannelInput.SelectedIndex==0;}
    private async void OnRecordIssuedClick(object? sender,RoutedEventArgs e)
    {
        if(_selected is not {IsDraft:true}||_dirty)return;int id=_selected.ID;
        string? number=ActualNumberInput.Text,reference=KsefInput.Text;
        string channel=ChannelInput.SelectedIndex==0?"KSeF":"Other permitted channel";bool confirmed=ConfirmIssuedInput.IsChecked==true;
        await PerformAsync(async ct=>{await _service.RecordIssuedAsync(id,number,channel,reference,confirmed,ct);return id;},"Already-issued invoice recorded. Quarterly reports will include its sale date and total.");
    }
    private void OnShowDeleteVoidClick(object? sender,RoutedEventArgs e)
    {
        if(_selected is null||_selected.Status==InvoiceRules.Voided)return;
        RecordPanel.IsVisible=false;DeleteVoidPanel.IsVisible=true;
        bool recorded=_selected.IsRecorded;
        DeleteVoidText.Text=recorded?"Exclude this erroneous/corrected local record from SICC reports? This does not cancel or correct a legally issued invoice. Historical data is retained.":"Delete this unissued draft and its lines?";
        VoidReasonInput.IsVisible=ConfirmVoidInput.IsVisible=recorded;VoidReasonInput.Text="";ConfirmVoidInput.IsChecked=false;
    }
    private void OnCancelDeleteVoidClick(object? sender,RoutedEventArgs e)=>DeleteVoidPanel.IsVisible=false;
    private async void OnDeleteVoidClick(object? sender,RoutedEventArgs e)
    {
        if(_selected is null)return;int id=_selected.ID;
        if(_selected.IsDraft)await PerformAsync(async ct=>{await _service.DeleteDraftAsync(id,ct);return null;},"Draft deleted.");
        else{bool confirmed=ConfirmVoidInput.IsChecked==true;string? reason=VoidReasonInput.Text;
            await PerformAsync(async ct=>{await _service.VoidRecordedAsync(id,reason,confirmed,ct);return id;},"Local record excluded; invoice history retained.");}
    }

    private async void OnExportPdfClick(object? sender,RoutedEventArgs e)
    {
        if(_selected is null||_dirty||_busy)return;var row=_selected;
        var storage=TopLevel.GetTopLevel(this)?.StorageProvider;
        if(storage is null||!storage.CanSave){Message("Local save dialog unavailable.","Warning");return;}
        var cts=new CancellationTokenSource();Start(cts);
        try
        {
            string safe=string.Concat((row.InvoiceNumber??$"draft_{row.ID}").Select(c=>char.IsLetterOrDigit(c)?c:'_'));
            var file=await storage.SaveFilePickerAsync(new FilePickerSaveOptions{Title="Export local invoice PDF",SuggestedFileName="sicc_"+safe+".pdf",
                DefaultExtension="pdf",ShowOverwritePrompt=true,FileTypeChoices=new[]{new FilePickerFileType("PDF"){Patterns=new[]{"*.pdf"}}}});
            if(file is null)return;cts.Token.ThrowIfCancellationRequested();
            string? path=file.TryGetLocalPath();if(string.IsNullOrWhiteSpace(path)){Message("Choose a local file destination.","Warning");return;}
            await InvoicePdfWriter.WriteAsync(row,path,File.Exists(path),cts.Token);
            Message("PDF saved. This is a local preview/archive, not a KSeF issuance.","Success");
        }catch(OperationCanceledException){Message("PDF export cancelled.","Warning");}
        catch(Exception){Message("PDF export failed. Check the destination and permissions.","Danger");}
        finally{Finish(cts);}
    }
}
