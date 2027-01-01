using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Project_SICC.Data;

// Generated entirely on the user's computer. A local PDF is not a KSeF
// transmission or substitute for an externally issued structured invoice.
internal static class InvoicePdfWriter
{
    private static readonly CultureInfo Pl=CultureInfo.GetCultureInfo("pl-PL");
    private static string Money(decimal v)=>v.ToString("N2",Pl)+" PLN";

    internal static Task WriteAsync(InvoiceRow invoice,string path,bool overwrite,CancellationToken ct)=>Task.Run(()=>
    {
        if(!string.Equals(Path.GetExtension(path),".pdf",StringComparison.OrdinalIgnoreCase))throw new IOException("A PDF destination is required.");
        string destination=Path.GetFullPath(path);
        string directory=Path.GetDirectoryName(destination)??throw new IOException("Missing destination folder.");
        string temp=Path.Combine(directory,$".sicc-invoice-{Guid.NewGuid():N}.tmp");
        try
        {
            ct.ThrowIfCancellationRequested();
            QuestPDF.Settings.License=LicenseType.Community;
            Document.Create(doc=>
            {
                doc.Page(page=>
                {
                    page.Size(PageSizes.A4);page.Margin(36);page.DefaultTextStyle(t=>t.FontSize(10).FontFamily("Lato"));
                    page.Header().Column(c=>
                    {
                        c.Item().Text(invoice.IsDraft?"PROJEKT FAKTURY":"FAKTURA — KOPIA EWIDENCYJNA").FontSize(22).SemiBold().FontColor(Colors.BlueGrey.Darken3);
                        c.Item().Text(invoice.NumberText).FontSize(13).SemiBold();
                        c.Item().Text(invoice.IsDraft?"Dokument roboczy — nie wystawiono w KSeF.":invoice.Status==InvoiceRules.Voided?
                            "Wyłączony zapis lokalny — nie jest korektą w KSeF.":"Kopia robocza/ewidencyjna dokumentu wystawionego poza SICC; nie stanowi oryginału KSeF.")
                            .FontColor(Colors.BlueGrey.Darken1).FontSize(9);
                        c.Item().PaddingTop(8).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                    });
                    page.Content().PaddingVertical(13).Column(c=>
                    {
                        c.Spacing(14);
                        c.Item().Row(r=>
                        {
                            r.RelativeItem().Column(s=>{
                                s.Spacing(3);s.Item().Text("SPRZEDAWCA").SemiBold().FontColor(Colors.BlueGrey.Darken2);
                                s.Item().Text(invoice.SellerName).Bold();s.Item().Text(string.IsNullOrWhiteSpace(invoice.SellerAddress)?"Adres nieuzupełniony":invoice.SellerAddress);
                                if(!string.IsNullOrWhiteSpace(invoice.SellerTaxIdentifier))s.Item().Text("NIP: "+invoice.SellerTaxIdentifier);
                            });
                            r.Spacing(24);
                            r.RelativeItem().Column(s=>{
                                s.Spacing(3);s.Item().Text("NABYWCA").SemiBold().FontColor(Colors.BlueGrey.Darken2);
                                s.Item().Text(invoice.BuyerName).Bold();s.Item().Text(string.IsNullOrWhiteSpace(invoice.BuyerAddress)?"Adres nieuzupełniony":invoice.BuyerAddress);
                                if(!string.IsNullOrWhiteSpace(invoice.BuyerTaxIdentifier))s.Item().Text("NIP: "+invoice.BuyerTaxIdentifier);
                            });
                        });
                        c.Item().Background(Colors.Grey.Lighten4).Padding(10).Row(r=>
                        {
                            r.RelativeItem().Column(s=>{s.Item().Text("Data sprzedaży").FontColor(Colors.Grey.Darken2);s.Item().Text(invoice.SaleDate.ToString("yyyy-MM-dd")).SemiBold();});
                            r.RelativeItem().Column(s=>{s.Item().Text("Data wystawienia").FontColor(Colors.Grey.Darken2);s.Item().Text(invoice.IssueDate.ToString("yyyy-MM-dd")).SemiBold();});
                            r.RelativeItem().Column(s=>{s.Item().Text("Termin płatności").FontColor(Colors.Grey.Darken2);s.Item().Text(invoice.PaymentDueDate?.ToString("yyyy-MM-dd")??"—").SemiBold();});
                        });
                        c.Item().Text("Umowa: "+invoice.ContractNumber).FontSize(9);
                        if(!string.IsNullOrWhiteSpace(invoice.KsefReference))c.Item().Text("Numer KSeF (zapisany): "+invoice.KsefReference).FontSize(9);
                        c.Item().Table(t=>
                        {
                            t.ColumnsDefinition(columns=>
                            {
                                columns.ConstantColumn(24);
                                columns.RelativeColumn(2.5f);
                                columns.RelativeColumn(.85f);
                                columns.RelativeColumn(.85f);
                                columns.RelativeColumn(1.05f);
                                columns.RelativeColumn(.65f);
                                columns.RelativeColumn(1.1f);
                            });
                            t.Header(h=>
                            {
                                foreach(string label in new[]{"Lp.","Nazwa towaru/usługi","Ilość","J.m.","Cena netto","VAT","Brutto"})
                                    h.Cell().Background(Colors.BlueGrey.Darken3).Padding(6).Text(label).FontColor(Colors.White).SemiBold().FontSize(9);
                            });
                            foreach(var line in invoice.Lines)
                            {
                                t.Cell().Element(Cell).Text(line.Position.ToString(Pl));
                                t.Cell().Element(Cell).Text(line.Description);
                                t.Cell().Element(Cell).Text(line.Quantity.ToString("0.####",Pl));
                                t.Cell().Element(Cell).Text(line.Unit);
                                t.Cell().Element(Cell).AlignRight().Text(line.UnitNet.ToString("N2",Pl));
                                t.Cell().Element(Cell).AlignRight().Text(line.VatCode=="zw"?"zw":line.VatCode+"%");
                                t.Cell().Element(Cell).AlignRight().Text(line.Gross.ToString("N2",Pl));
                            }
                        });
                        c.Item().AlignRight().Width(230).Column(s=>
                        {
                            s.Spacing(5);
                            s.Item().Row(r=>{r.RelativeItem().Text("Wartość netto");r.RelativeItem().AlignRight().Text(Money(invoice.TotalNet));});
                            s.Item().Row(r=>{r.RelativeItem().Text("VAT");r.RelativeItem().AlignRight().Text(Money(invoice.TotalVat));});
                            s.Item().Background(Colors.BlueGrey.Darken3).Padding(9).Row(r=>{
                                r.RelativeItem().Text("RAZEM").FontColor(Colors.White).SemiBold();
                                r.RelativeItem().AlignRight().Text(Money(invoice.TotalGross)).FontColor(Colors.White).Bold().FontSize(12);
                            });
                        });
                        if(!string.IsNullOrWhiteSpace(invoice.Notes))c.Item().Column(s=>{s.Item().Text("Uwagi").SemiBold();s.Item().Text(invoice.Notes);});
                    });
                    page.Footer().AlignCenter().Text(t=>{t.Span("SICC • dokument lokalny | ");t.CurrentPageNumber();t.Span(" / ");t.TotalPages();});
                });
            }).GeneratePdf(temp);
            ct.ThrowIfCancellationRequested();
            File.Move(temp,destination,overwrite);
        }
        finally{if(File.Exists(temp)){try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}}
    },ct);
    private static IContainer Cell(IContainer c)=>c.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6);
}
