using System;
using System.Collections.Generic;

namespace Project_SICC.ViewModels;

// UI prototype only. All rows here are explicitly fictional; this model never
// accesses AppDbContext, the filesystem, or the user's business records.
public sealed class SpreadsheetExportViewModel : ViewModelBase
{
    internal sealed record Field(string Label, bool Default = true, bool Sensitive = false, int Width = 120);
    internal sealed record Example(string[] Values, DateTime? Date = null, string? Status = null);
    internal sealed record Dataset(string Name, string Slug, string Description, Field[] Fields, Example[] Rows,
        string? DateLabel = null, string? StatusLabel = null, string[]? Statuses = null);

    internal static IReadOnlyList<Dataset> Samples { get; } = new Dataset[]
    {
        new("Clients", "clients", "Client records and optional financial or personal details.",
            new Field[] { new("ID", Width:65), new("Name"), new("Surname"), new("Company type", Width:135),
                new("Revenue", false, true), new("Tax", false, true), new("PESEL", false, true), new("Address", false, true, 200) },
            new Example[] {
                new(new[]{"101","Anna","Przykładowa","Sole trader","1,250.00","237.50","SAMPLE-001","Example Street 1"}),
                new(new[]{"102","Jan","Testowy","Individual","850.00","161.50","SAMPLE-002","Example Street 2"}),
                new(new[]{"103","Marta","Demonstracyjna","Company","2,400.00","456.00","SAMPLE-003","Example Street 3"}),
                new(new[]{"104","Adam","Wzorcowy","Individual","500.00","95.00","SAMPLE-004","Example Street 4"}) }),
        new("Contractors", "contractors", "Supplier profiles with business and optional billing details.",
            new Field[] { new("ID", Width:65), new("Name"), new("Company", Width:165), new("City", Width:110),
                new("Country", false), new("Email", false, true, 190), new("Phone", false, true, 150),
                new("Tax identifier", false, true, 135), new("Billing address", false, true, 190), new("Postal code", false, true) },
            new Example[] {
                new(new[]{"201","Example contact A","Demo Supplies","Kraków","Poland","demo-a@example.invalid","SAMPLE PHONE","SAMPLE-NIP-A","Demo Road 1","SAMPLE"}),
                new(new[]{"202","Example contact B","Sample Studio","Gliwice","Poland","demo-b@example.invalid","SAMPLE PHONE","SAMPLE-NIP-B","Demo Road 2","SAMPLE"}),
                new(new[]{"203","Example contact C","Test Services","Olkusz","Poland","demo-c@example.invalid","SAMPLE PHONE","SAMPLE-NIP-C","Demo Road 3","SAMPLE"}) }),
        new("Contracts", "contracts", "All agreements, including current, upcoming, expired and archived records.",
            new Field[]{new("ID",false,Width:65), new("Contract no.",Width:135),new("Contractor",Width:165), new("Start date"), new("End date"),
                new("Value",Width:100),new("Status",Width:100),new("Contractor ID",false)},
            new Example[]{
                new(new[]{"301","DEMO-2026-01","Demo Supplies","2026-01-01","2027-01-01","2,500.00","Current","201"},new DateTime(2026,1,1),"Current"),
                new(new[]{"302","DEMO-2027-02","Sample Studio","2027-02-01","2027-11-30","4,800.00","Upcoming","202"},new DateTime(2027,2,1),"Upcoming"),
                new(new[]{"303","DEMO-2025-03","Test Services","2025-07-01","2026-06-30","1,200.00","Expired","203"},new DateTime(2025,7,1),"Expired"),
                new(new[]{"304","DEMO-2026-04","Demo Supplies","2026-04-01","2027-04-01","3,000.00","Archived","201"},new DateTime(2026,4,1),"Archived")},
            "Start date range (optional)", "Agreement status", new[]{"All statuses","Current","Upcoming","Expired","Archived"}),
        new("Contracts history", "contracts_history", "Archived and expired agreements; activity events are a separate dataset.",
            new Field[]{new("Contract no.",Width:135),new("Contractor",Width:165),new("Start date"),new("End date"),new("Value",Width:100),new("Status",Width:100)},
            new Example[]{
                new(new[]{"DEMO-2025-03","Test Services","2025-07-01","2026-06-30","1,200.00","Expired"}, new DateTime(2025,7,1),"Expired"),
                new(new[]{"DEMO-2026-04","Demo Supplies","2026-04-01","2027-04-01","3,000.00","Archived"},new DateTime(2026,4,1),"Archived")},
            "Start date range (optional)", "Agreement status", new[]{"All statuses","Expired","Archived"}),
        new("Contract activity log", "contract_activity", "Recorded contract events and changed field names.",
            new Field[]{new("Contract no.",Width:135),new("Event",Width:105),new("Occurred at",Width:160),new("Changed fields",Width:190),new("Contract ID",false),new("Contractor ID",false)},
            new Example[]{
                new(new[]{"DEMO-2026-01","Created","2026-01-02 09:00","ContractNumber, Value","301","201"},new DateTime(2026,1,2),"Created"),
                new(new[]{"DEMO-2026-01","Updated","2026-05-10 14:30","Value","301","201"},new DateTime(2026,5,10),"Updated"),
                new(new[]{"DEMO-2026-04","Archived","2026-11-01 11:15","IsActive","304","201"},new DateTime(2026,11,1),"Archived")},
            "Event date range (optional)","Event type",new[]{"All events","Created","Updated","Archived","Reactivated","Deleted"}),
        new("Products", "products", "Supplier product and service catalogue, including suggested prices.",
            new Field[]{new("ID",false,Width:65),new("Company",Width:165),new("Product name",Width:175),new("Suggested price",Width:135),new("Comment",false,true,200)},
            new Example[]{
                new(new[]{"401","Demo Supplies","Office paper","29.90","Example catalogue note"}),
                new(new[]{"402","Sample Studio","Design service","350.00","Example project note"}),
                new(new[]{"403","Test Services","Maintenance","129.00","Example service note"}),
                new(new[]{"404","Demo Supplies","Printer toner","89.50","Example catalogue note"}) })
    };
}
