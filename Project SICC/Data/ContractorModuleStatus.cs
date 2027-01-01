using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Project_SICC.Data;

public static class ContractorModuleStatus
{
    public const int Total = 5;
    public static async Task<int> CountConnectedAsync()
    {
        // Each read validates the mapped schema without loading real contact data.
        var results = await Task.WhenAll(
            Probe(async (db, ct) => { await db.Contractors.Where(x => x.ID < 0).AsNoTracking().ToListAsync(ct); }),
            Probe(async (db, ct) => {
                await db.Contracts.Where(x => x.ID < 0).AsNoTracking().ToListAsync(ct);
                await db.Contractors.Where(x => x.ID < 0).AsNoTracking().ToListAsync(ct);
                await db.ContractAuditEntries.Where(x => x.ID < 0).AsNoTracking().ToListAsync(ct);
            }),
            Probe(async (db, ct) => {
                await db.Contracts.Where(x => x.ID < 0).AsNoTracking().ToListAsync(ct);
                await db.ContractAuditEntries.Where(x => x.ID < 0).AsNoTracking().ToListAsync(ct);
            }),
            Probe(async (db, ct) => { await db.Products.Where(x => x.ID < 0).AsNoTracking().ToListAsync(ct); }),
            Probe(async (db, ct) => { await db.Invoices.Where(x => x.ID < 0).AsNoTracking().ToListAsync(ct); await db.InvoiceLines.Where(x => x.ID < 0).AsNoTracking().ToListAsync(ct); })
        );
        return results.Count(connected => connected);
    }

    private static async Task<bool> Probe(Func<AppDbContext, CancellationToken, Task> action)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var db = new AppDbContext();
            await action(db, timeout.Token);
            return true;
        }
        catch { return false; }
    }
}
