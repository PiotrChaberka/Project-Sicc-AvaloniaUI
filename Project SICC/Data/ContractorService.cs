using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Project_SICC.Data;

public sealed class ContractorOperationException : Exception
{
    public ContractorOperationException(string message) : base(message) { }
}

public sealed class ContractorService
{
    private readonly Func<AppDbContext> _createContext;
    public ContractorService(Func<AppDbContext>? createContext = null) => _createContext = createContext ?? (() => new AppDbContext());
    public async Task<List<Contractor>> GetAllAsync()
    {
        using var db = _createContext();
        return await db.Contractors.AsNoTracking()
            .OrderBy(c => c.Company).ThenBy(c => c.Name).ThenBy(c => c.ID)
            .ToListAsync();
    }

    public async Task<int> SaveAsync(Contractor input, int? selectedId)
    {
        NormalizeAndValidate(input);
        using var db = _createContext();

        var normalizedName = input.Name.ToLowerInvariant();
        var normalizedCompany = input.Company.ToLowerInvariant();
        var normalizedEmail = input.Email.ToLowerInvariant();
        var excludedId = selectedId.GetValueOrDefault();
        var duplicate = await db.Contractors.AnyAsync(c =>
            c.ID != excludedId &&
            c.Name.ToLower() == normalizedName &&
            c.Company.ToLower() == normalizedCompany &&
            c.Email.ToLower() == normalizedEmail);
        if (duplicate)
            throw new ContractorOperationException("A contractor with the same name, company and email already exists.");

        Contractor contractor;
        if (selectedId.HasValue)
        {
            contractor = await db.Contractors.FindAsync(selectedId.Value)
                ?? throw new ContractorOperationException("This contractor no longer exists. Refresh the directory.");
            contractor.IsIssuer = input.IsIssuer;
            contractor.Name = input.Name;
            contractor.Company = input.Company;
            contractor.Email = input.Email;
            contractor.PhoneNumber = input.PhoneNumber;
            contractor.TaxIdentifier = input.TaxIdentifier;
            contractor.BillingAddress = input.BillingAddress;
            contractor.PostalCode = input.PostalCode;
            contractor.City = input.City;
            contractor.Country = input.Country;
        }
        else
        {
            contractor = input;
            db.Contractors.Add(contractor);
        }

        await db.SaveChangesAsync();
        return contractor.ID;
    }

    public async Task DeleteAsync(int id)
    {
        using var db = _createContext();
        var contractor = await db.Contractors.FindAsync(id)
            ?? throw new ContractorOperationException("This contractor no longer exists. Refresh the directory.");

        if (await db.Contracts.AnyAsync(c => c.ContractorID == id))
            throw new ContractorOperationException("This contractor has linked contracts. Remove or reassign those contracts before deleting the profile.");

        if (await db.SimplifiedSales.AnyAsync(s => s.IssuerContractorId == id))
            throw new ContractorOperationException("This contractor has linked sales records and cannot be deleted. Keep the historical issuer profile.");

        if (await db.Invoices.AnyAsync(x => x.IssuerContractorId == id))
            throw new ContractorOperationException("This contractor has linked invoices and cannot be deleted.");
        db.Contractors.Remove(contractor);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException pg &&
                                           pg.SqlState == Npgsql.PostgresErrorCodes.ForeignKeyViolation)
        {
            throw new ContractorOperationException("This contractor is linked to other records and cannot be deleted.");
        }
    }

    public static void NormalizeAndValidate(Contractor contractor)
    {
        contractor.Name = (contractor.Name ?? "").Trim();
        contractor.Company = (contractor.Company ?? "").Trim();
        contractor.Email = (contractor.Email ?? "").Trim();
        contractor.PhoneNumber = (contractor.PhoneNumber ?? "").Trim();
        contractor.TaxIdentifier = Optional(contractor.TaxIdentifier);
        contractor.BillingAddress = Optional(contractor.BillingAddress);
        contractor.PostalCode = Optional(contractor.PostalCode);
        contractor.City = Optional(contractor.City);
        contractor.Country = Optional(contractor.Country);

        if (string.IsNullOrWhiteSpace(contractor.Name) ||
            string.IsNullOrWhiteSpace(contractor.Company) ||
            string.IsNullOrWhiteSpace(contractor.Email) ||
            string.IsNullOrWhiteSpace(contractor.PhoneNumber))
            throw new ContractorOperationException("Fill in the name, company, email and phone number.");

        if (contractor.Name.Length > 200 || contractor.Company.Length > 200 ||
            contractor.Email.Length > 254 || contractor.PhoneNumber.Length > 40 ||
            contractor.TaxIdentifier?.Length > 40 || contractor.BillingAddress?.Length > 250 ||
            contractor.PostalCode?.Length > 20 || contractor.City?.Length > 100 ||
            contractor.Country?.Length > 100)
            throw new ContractorOperationException("One or more fields exceed the maximum permitted length.");

        if (!MailAddress.TryCreate(contractor.Email, out var mail) ||
            !string.Equals(mail.Address, contractor.Email, StringComparison.OrdinalIgnoreCase))
            throw new ContractorOperationException("Enter a valid email address.");

        if (contractor.PhoneNumber.Count(char.IsDigit) < 5 ||
            contractor.PhoneNumber.Any(c => !char.IsDigit(c) && !"+() .-".Contains(c)))
            throw new ContractorOperationException("Enter a valid phone number, including the country code if needed.");
    }

    private static string? Optional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
