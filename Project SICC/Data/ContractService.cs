using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Transactions;
using Microsoft.EntityFrameworkCore;

namespace Project_SICC.Data;

public sealed record ContractorOption(int ID, string Name, string Company)
{
    public string Label => $"#{ID} - {Company} ({Name})";
}

public sealed record ContractRow(int ID, int ContractorID, string ContractNumber, string ContractorName, DateTime StartDate,
    DateTime EndDate, decimal Value, bool IsActive)
{
    public string Status => !IsActive ? "Archived" : EndDate.Date < DateTime.Today ? "Expired"
        : StartDate.Date > DateTime.Today ? "Upcoming" : "Active";
    public bool IsCurrent => Status is "Active" or "Upcoming";
    public string Period => $"{StartDate:yyyy-MM-dd} - {EndDate:yyyy-MM-dd}";
    public string StartText => StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string EndText => EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string ValueText => Value.ToString("N2");
}

public sealed class ContractService
{
    public async Task<List<ContractorOption>> GetContractorsAsync()
    {
        using var db = new AppDbContext();
        return await db.Contractors.AsNoTracking().OrderBy(c => c.Company).ThenBy(c => c.Name)
            .Select(c => new ContractorOption(c.ID, c.Name, c.Company)).ToListAsync();
    }

    public async Task<List<ContractRow>> GetAllAsync()
    {
        using var db = new AppDbContext();
        return await db.Contracts.AsNoTracking().OrderByDescending(c => c.StartDate).ThenByDescending(c => c.ID)
            .Select(c => new ContractRow(c.ID, c.ContractorID, c.ContractNumber,
                c.Contractor.Company + " (" + c.Contractor.Name + ")", c.StartDate, c.EndDate, c.Value, c.IsActive))
            .ToListAsync();
    }

    public async Task<List<ContractAuditEntry>> GetHistoryAsync()
    {
        using var db = new AppDbContext();
        return await db.ContractAuditEntries.AsNoTracking().OrderByDescending(e => e.OccurredAt)
            .ThenByDescending(e => e.ID).ToListAsync();
    }

    public async Task<int> SaveAsync(Contract input, int? selectedId)
    {
        input.ContractNumber = CatalogRules.Required(input.ContractNumber, "a contract number", 120);
        CatalogRules.ValidateMoney(input.Value, "Contract value");
        input.StartDate = DateTime.SpecifyKind(input.StartDate.Date, DateTimeKind.Utc);
        input.EndDate = DateTime.SpecifyKind(input.EndDate.Date, DateTimeKind.Utc);
        if (input.EndDate < input.StartDate) throw new CatalogValidationException("End date cannot precede start date.");
        if (input.ContractorID <= 0) throw new CatalogValidationException("Select a contractor.");

        using var db = new AppDbContext();
        if (!await db.Contractors.AnyAsync(c => c.ID == input.ContractorID))
            throw new CatalogValidationException("The selected contractor no longer exists. Refresh the list.");
        int excludedId = selectedId.GetValueOrDefault();
        string number = input.ContractNumber.ToLowerInvariant();
        if (await db.Contracts.AnyAsync(c => c.ID != excludedId && c.ContractNumber.ToLower() == number))
            throw new CatalogValidationException("This contract number already exists.");

        // Keep the business mutation and audit record atomic; an ambient test
        // transaction can be used to verify this flow without retaining test data.
        await using var tx = Transaction.Current is null ? await db.Database.BeginTransactionAsync() : null;
        Contract item;
        string eventType;
        var changes = new List<string>();
        if (selectedId.HasValue)
        {
            item = await db.Contracts.FindAsync(selectedId.Value)
                ?? throw new CatalogValidationException("Contract no longer exists. Refresh the list.");
            eventType = item.IsActive != input.IsActive ? (input.IsActive ? "Reactivated" : "Archived") : "Updated";
            if (item.ContractorID != input.ContractorID) changes.Add("Contractor");
            if (item.ContractNumber != input.ContractNumber) changes.Add("Number");
            if (item.StartDate != input.StartDate) changes.Add("Start date");
            if (item.EndDate != input.EndDate) changes.Add("End date");
            if (item.Value != input.Value) changes.Add("Value");
            if (item.IsActive != input.IsActive) changes.Add("Active flag");
            if (changes.Count == 0) return item.ID;

            item.ContractorID = input.ContractorID;
            item.ContractNumber = input.ContractNumber;
            item.StartDate = input.StartDate;
            item.EndDate = input.EndDate;
            item.Value = input.Value;
            item.IsActive = input.IsActive;
        }
        else
        {
            item = input;
            eventType = "Created";
            changes.Add("Contract created");
            db.Contracts.Add(item);
        }

        await db.SaveChangesAsync();
        db.ContractAuditEntries.Add(Audit(item, eventType, string.Join(", ", changes)));
        await db.SaveChangesAsync();
        if (tx is not null) await tx.CommitAsync();
        return item.ID;
    }

    public async Task DeleteAsync(int id)
    {
        using var db = new AppDbContext();
        var item = await db.Contracts.FindAsync(id)
            ?? throw new CatalogValidationException("Contract no longer exists. Refresh the list.");
        if (await db.Invoices.AnyAsync(x => x.ContractId == id))
            throw new CatalogValidationException("This contract is referenced by invoices and cannot be deleted.");
        db.ContractAuditEntries.Add(Audit(item, "Deleted", "Contract deleted"));
        db.Contracts.Remove(item);
        await db.SaveChangesAsync();
    }

    private static ContractAuditEntry Audit(Contract item, string eventType, string changes) => new()
    {
        ContractID = item.ID, ContractorID = item.ContractorID, ContractNumber = item.ContractNumber,
        EventType = eventType, ChangedFields = changes, OccurredAt = DateTime.UtcNow
    };
}
