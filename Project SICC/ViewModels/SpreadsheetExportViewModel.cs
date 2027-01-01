using System;
using System.Collections.Generic;

namespace Project_SICC.ViewModels;

public sealed class SpreadsheetExportViewModel : ViewModelBase
{
    internal sealed record Field(string Label, bool Default = true, bool Sensitive = false, int Width = 120);
    internal sealed record Row(object?[] Values, DateTime? Date = null, string? Status = null);
    internal sealed record Dataset(string Name, string Slug, string Description, Field[] Fields,
        string? DateLabel = null, string? StatusLabel = null, string[]? Statuses = null);

    internal static IReadOnlyList<Dataset> Datasets { get; } = new Dataset[]
    {
        new("Clients", "clients", "Individual and business clients, including optional tax identifiers and financial details.",
            new Field[] { new("ID", Width:65), new("Name"), new("Surname"), new("Company type", Width:135),
                new("Revenue", false, true), new("Tax", false, true), new("PESEL", false, true), new("Address", false, true, 200), new("Client kind", Width:110), new("Company name", Width:180), new("Tax identifier", false, true, 135), new("Business contact name", false, true, 170),
                new("Email", false, true, 190), new("Phone", false, true, 150), new("Billing address", false, true, 200) }),
        new("Contractors", "contractors", "Supplier and own-issuer profiles with optional billing details.",
            new Field[] { new("ID", Width:65), new("Name"), new("Company", Width:165), new("City", Width:110),
                new("Country", false), new("Email", false, true, 190), new("Phone", false, true, 150),
                new("Tax identifier", false, true, 135), new("Billing address", false, true, 190), new("Postal code", false, true), new("Role", Width:140) }),
        new("Contracts", "contracts", "All agreements, including active, upcoming, expired and archived records.",
            new Field[]{new("ID",false,Width:65), new("Contract no.",Width:135),new("Contractor",Width:165),new("Start date"),new("End date"),
                new("Value",Width:100),new("Status",Width:100),new("Contractor ID",false)},
            "Start date range (optional)", "Agreement status", new[]{"All statuses","Active","Upcoming","Expired","Archived"}),
        new("Contracts history", "contracts_history", "Archived and expired agreements; activity events are a separate dataset.",
            new Field[]{new("Contract no.",Width:135),new("Contractor",Width:165),new("Start date"),new("End date"),new("Value",Width:100),new("Status",Width:100)},
            "Start date range (optional)", "Agreement status", new[]{"All statuses","Expired","Archived"}),
        new("Contract activity log", "contract_activity", "Recorded contract events and changed field names.",
            new Field[]{new("Contract no.",Width:135),new("Event",Width:105),new("Occurred at",Width:160),new("Changed fields",Width:190),new("Contract ID",false),new("Contractor ID",false)},
            "Event date range (optional)","Event type",new[]{"All events","Created","Updated","Archived","Reactivated","Deleted"}),
        new("Products", "products", "Supplier product and service catalogue, including suggested prices.",
            new Field[]{new("ID",false,Width:65),new("Company",Width:165),new("Product name",Width:175),new("Suggested price",Width:135),new("Comment",false,true,200)})
    };
}
