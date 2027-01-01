using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using static Project_SICC.ViewModels.SpreadsheetExportViewModel;

namespace Project_SICC.Data;

// SELECT-only projections. Sensitive values are projected only for the
// individual columns the user explicitly selected; no entity is tracked.
internal sealed class SpreadsheetExportService
{
    private readonly Func<AppDbContext> _createContext;
    public SpreadsheetExportService(Func<AppDbContext>? createContext = null) => _createContext = createContext ?? (() => new AppDbContext());

    public async Task<Row[]> LoadAsync(Dataset dataset, IReadOnlySet<int> sensitive, CancellationToken ct)
    {
        await using var db = _createContext();
        db.Database.SetCommandTimeout(30);
        switch (dataset.Slug)
        {
            case "clients":
            {
                bool revenue=sensitive.Contains(4), tax=sensitive.Contains(5), pesel=sensitive.Contains(6), address=sensitive.Contains(7), identifier=sensitive.Contains(10),
                    contact=sensitive.Contains(11), email=sensitive.Contains(12), phone=sensitive.Contains(13), billing=sensitive.Contains(14);
                var records=await db.Clients.AsNoTracking().OrderBy(x=>x.Id)
                    .Select(x=>new {x.Id,Name=x.IsBusiness?null:x.Name,Surname=x.IsBusiness?null:x.Surname,x.CompanyType,Revenue=revenue?(decimal?)x.Revenue:null,
                        Tax=tax?(decimal?)x.Tax:null,PESEL=pesel&&!x.IsBusiness?x.PESEL:null,Address=address?x.Address:null,x.IsBusiness,x.CompanyName,TaxIdentifier=identifier?x.TaxIdentifier:null,
                        ContactName=contact&&x.IsBusiness?(x.Name+" "+x.Surname):null,Email=email?x.Email:null,Phone=phone?x.PhoneNumber:null,Billing=billing?x.BillingAddress:null}).ToListAsync(ct);
                return records.Select(x=>new Row(new object?[]{x.Id,x.Name,x.Surname,x.CompanyType,x.Revenue,x.Tax,x.PESEL,x.Address,x.IsBusiness?"Business":"Individual",x.CompanyName,x.TaxIdentifier,x.ContactName?.Trim(),x.Email,x.Phone,x.Billing})).ToArray();
            }
            case "contractors":
            {
                bool email=sensitive.Contains(5), phone=sensitive.Contains(6), tax=sensitive.Contains(7),
                    address=sensitive.Contains(8), postal=sensitive.Contains(9);
                var records=await db.Contractors.AsNoTracking().OrderBy(x=>x.ID)
                    .Select(x=>new {x.ID,x.Name,x.Company,x.City,x.Country,Email=email?x.Email:null,
                        Phone=phone?x.PhoneNumber:null,Tax=tax?x.TaxIdentifier:null,Address=address?x.BillingAddress:null,
                        Postal=postal?x.PostalCode:null,x.IsIssuer}).ToListAsync(ct);
                return records.Select(x=>new Row(new object?[]{x.ID,x.Name,x.Company,x.City,x.Country,x.Email,x.Phone,x.Tax,x.Address,x.Postal,x.IsIssuer?"Own issuer":"External contractor"})).ToArray();
            }
            case "contracts":
            case "contracts_history":
            {
                var records=await db.Contracts.AsNoTracking().OrderBy(x=>x.ID)
                    .Select(c=>new ContractRow(c.ID,c.ContractorID,c.ContractNumber,c.Contractor.Company+" ("+c.Contractor.Name+")",
                        c.StartDate,c.EndDate,c.Value,c.IsActive)).ToListAsync(ct);
                if(dataset.Slug=="contracts_history")
                    return records.Where(c=>!c.IsCurrent).Select(c=>new Row(new object?[]{c.ContractNumber,c.ContractorName,
                        c.StartDate.Date,c.EndDate.Date,c.Value,c.Status},c.StartDate,c.Status)).ToArray();
                return records.Select(c=>new Row(new object?[]{c.ID,c.ContractNumber,c.ContractorName,c.StartDate.Date,
                    c.EndDate.Date,c.Value,c.Status,c.ContractorID},c.StartDate,c.Status)).ToArray();
            }
            case "contract_activity":
            {
                var records=await db.ContractAuditEntries.AsNoTracking().OrderByDescending(x=>x.OccurredAt).ThenByDescending(x=>x.ID)
                    .Select(x=>new {x.ContractNumber,x.EventType,x.OccurredAt,x.ChangedFields,x.ContractID,x.ContractorID}).ToListAsync(ct);
                return records.Select(x=>new Row(new object?[]{x.ContractNumber,x.EventType,x.OccurredAt.ToLocalTime(),
                    x.ChangedFields,x.ContractID,x.ContractorID},x.OccurredAt.ToLocalTime(),x.EventType)).ToArray();
            }
            case "products":
            {
                bool comment=sensitive.Contains(4);
                var records=await db.Products.AsNoTracking().OrderBy(x=>x.ID)
                    .Select(x=>new {x.ID,x.Company,x.ProductName,x.SuggestedPrice,Comment=comment?x.Comment:null}).ToListAsync(ct);
                return records.Select(x=>new Row(new object?[]{x.ID,x.Company,x.ProductName,x.SuggestedPrice,x.Comment})).ToArray();
            }
            default: throw new ArgumentOutOfRangeException(nameof(dataset));
        }
    }
}
