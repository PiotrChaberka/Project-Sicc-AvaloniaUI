using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Project_SICC.Data;

public sealed class ProductService
{
    public async Task<List<Product>> GetAllAsync()
    {
        using var db = new AppDbContext();
        return await db.Products.AsNoTracking().OrderBy(p => p.Company).ThenBy(p => p.ProductName).ThenBy(p => p.ID).ToListAsync();
    }

    public async Task<int> SaveAsync(Product input, int? selectedId)
    {
        input.Company = CatalogRules.Required(input.Company, "a company", 200);
        input.ProductName = CatalogRules.Required(input.ProductName, "a product name", 200);
        CatalogRules.ValidateMoney(input.SuggestedPrice, "Suggested price");
        input.Comment = string.IsNullOrWhiteSpace(input.Comment) ? null : input.Comment.Trim();
        if (input.Comment?.Length > 2000) throw new CatalogValidationException("Comment is limited to 2000 characters.");

        using var db = new AppDbContext();
        int excludedId = selectedId.GetValueOrDefault();
        var company = input.Company.ToLowerInvariant();
        var name = input.ProductName.ToLowerInvariant();
        if (await db.Products.AnyAsync(p => p.ID != excludedId &&
            p.Company.ToLower() == company && p.ProductName.ToLower() == name))
            throw new CatalogValidationException("A product with this name already exists for the selected company.");

        Product item;
        if (selectedId.HasValue)
        {
            item = await db.Products.FindAsync(selectedId.Value)
                ?? throw new CatalogValidationException("Product no longer exists. Refresh the list.");
            item.Company = input.Company;
            item.ProductName = input.ProductName;
            item.SuggestedPrice = input.SuggestedPrice;
            item.Comment = input.Comment;
        }
        else
        {
            item = input;
            db.Products.Add(item);
        }
        await db.SaveChangesAsync();
        return item.ID;
    }

    public async Task DeleteAsync(int id)
    {
        using var db = new AppDbContext();
        var item = await db.Products.FindAsync(id)
            ?? throw new CatalogValidationException("Product no longer exists. Refresh the list.");
        if (await db.InvoiceLines.AnyAsync(x => x.ProductId == id))
            throw new CatalogValidationException("This product is referenced by invoice lines and cannot be deleted.");
        db.Products.Remove(item);
        await db.SaveChangesAsync();
    }
}
