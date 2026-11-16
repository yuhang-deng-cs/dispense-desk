using DispenseDesk.Data;
using DispenseDesk.Domain.Entities;

namespace DispenseDesk.Core;

internal static class AuditExtensions
{
    /// <summary>Adds an audit row to the same unit of work, so it is saved (or rolled back) with the change.</summary>
    public static void Audit(this DispenseDeskDbContext db, TimeProvider clock, string category, string message) =>
        db.AuditEntries.Add(new AuditEntry
        {
            AtUtc = clock.GetUtcNow().UtcDateTime,
            Category = category,
            Message = message,
        });
}
