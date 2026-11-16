using DispenseDesk.Data;
using DispenseDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DispenseDesk.Core;

public sealed record DaySummary(int SalesCount, decimal SalesTotal, decimal GstTotal, int DispenseCount, decimal DispenseCharges);

public class ActivityService(IDbContextFactory<DispenseDeskDbContext> dbFactory, TimeProvider clock)
{
    public async Task<IReadOnlyList<AuditEntry>> GetRecentAsync(int take = 100, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.AuditEntries.AsNoTracking()
            .OrderByDescending(a => a.AtUtc)
            .ThenByDescending(a => a.Id)
            .Take(take)
            .ToListAsync(ct);
    }

    /// <summary>Takings for the pharmacy's local "today", converted to a UTC range for the query.</summary>
    public async Task<DaySummary> GetTodayAsync(CancellationToken ct = default)
    {
        var localNow = clock.GetLocalNow();
        var localMidnight = new DateTimeOffset(localNow.Date, localNow.Offset);
        var fromUtc = localMidnight.UtcDateTime;
        var toUtc = localMidnight.AddDays(1).UtcDateTime;

        await using var db = await dbFactory.CreateDbContextAsync(ct);

        // Amounts are summed in memory: SQLite cannot aggregate decimal columns server side.
        var sales = await db.Sales.AsNoTracking()
            .Where(s => s.CompletedAtUtc >= fromUtc && s.CompletedAtUtc < toUtc)
            .Select(s => new { s.AmountDue, s.GstTotal })
            .ToListAsync(ct);
        var dispenses = await db.DispenseRecords.AsNoTracking()
            .Where(d => d.DispensedAtUtc >= fromUtc && d.DispensedAtUtc < toUtc)
            .Select(d => d.PatientCharge)
            .ToListAsync(ct);

        return new DaySummary(sales.Count, sales.Sum(s => s.AmountDue), sales.Sum(s => s.GstTotal), dispenses.Count, dispenses.Sum());
    }
}
