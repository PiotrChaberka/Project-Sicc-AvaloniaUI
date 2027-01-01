using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Project_SICC.Data;

internal static class ClientIdentityRules
{
    internal const int MaximumBusinessMatches = 50;

    internal static string? NormalizeTaxIdentifier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var normalized = new string(value.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();
        if (normalized.Length == 0) return null;
        if (normalized.Length == 12 && normalized.StartsWith("PL", StringComparison.Ordinal) &&
            normalized.Skip(2).All(c => c >= '0' && c <= '9'))
            normalized = normalized.Substring(2);
        if (normalized.Length > 40 || !normalized.All(char.IsLetterOrDigit))
            throw new CatalogValidationException("Tax identifier must contain letters or digits (spaces and hyphens are allowed).");
        return normalized;
    }

    internal static void NormalizeAndValidate(Client client)
    {
        client.Address = CatalogRules.Required(client.Address, "an address", 250);
        client.CompanyType = client.CompanyType.Trim();
        client.BillingAddress = NormalizeOptional(client.BillingAddress, "Billing address", 250);
        client.Email = NormalizeOptional(client.Email, "Email", 254);
        client.PhoneNumber = NormalizeOptional(client.PhoneNumber, "Phone number", 50);
        if (client.Email is not null &&
            (!System.Net.Mail.MailAddress.TryCreate(client.Email, out var email) || email.Address != client.Email))
            throw new CatalogValidationException("Enter a valid contact email address.");

        if (client.IsBusiness)
        {
            client.CompanyName = CatalogRules.Required(client.CompanyName, "a company name", 200);
            client.TaxIdentifier = NormalizeTaxIdentifier(client.TaxIdentifier);
            // Personal contact names are optional, but a company does not have a personal PESEL.
            client.Name = NormalizeOptional(client.Name, "Contact first name", 200) ?? string.Empty;
            client.Surname = NormalizeOptional(client.Surname, "Contact last name", 200) ?? string.Empty;
            client.PESEL = string.Empty;
        }
        else
        {
            client.Name = CatalogRules.Required(client.Name, "a first name", 200);
            client.Surname = CatalogRules.Required(client.Surname, "a last name", 200);
            client.PESEL = CatalogRules.Required(client.PESEL, "a PESEL", 11);
            client.CompanyType = CatalogRules.Required(client.CompanyType, "a company type", 200);
            client.CompanyName = null;
            client.TaxIdentifier = null;
        }
        if (client.CompanyType.Length > 200)
            throw new CatalogValidationException("Company type is too long (maximum 200 characters).");
    }

    private static string? NormalizeOptional(string? input, string label, int maximum)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var value = input.Trim();
        if (value.Length > maximum)
            throw new CatalogValidationException($"{label} is too long (maximum {maximum} characters).");
        return value;
    }

    internal static async Task EnsureUniqueAsync(AppDbContext db, Client client, int? excludedId = null)
    {
        int id = excludedId ?? 0;
        if (client.IsBusiness)
        {
            if (client.TaxIdentifier is not null &&
                await db.Clients.AnyAsync(c => c.IsBusiness && c.Id != id && c.TaxIdentifier == client.TaxIdentifier))
                throw new CatalogValidationException("A business client with this tax identifier already exists. Search by NIP to find it.");
        }
        else if (await db.Clients.AnyAsync(c => !c.IsBusiness && c.Id != id && c.PESEL == client.PESEL))
        {
            throw new CatalogValidationException("A client with this PESEL already exists. Search by PESEL to find it.");
        }
    }

    internal static async Task<List<Client>> SearchBusinessAsync(AppDbContext db, string query)
    {
        query = query.Trim();
        if (query.Length == 0) return new List<Client>();
        var business = db.Clients.AsNoTracking().Where(c => c.IsBusiness);
        string? tax = null;
        try { tax = NormalizeTaxIdentifier(query); }
        catch (CatalogValidationException) { } // Company names can include punctuation.

        if (tax is not null)
        {
            var exact = await business.Where(c => c.TaxIdentifier == tax)
                .OrderBy(c => c.Id).Take(MaximumBusinessMatches + 1).ToListAsync();
            if (exact.Count > 0) return exact;
        }
        string name = query.ToLowerInvariant();
        return await business.Where(c => c.CompanyName != null && c.CompanyName.ToLower().Contains(name))
            .OrderBy(c => c.CompanyName).ThenBy(c => c.Id).Take(MaximumBusinessMatches + 1).ToListAsync();
    }
}
