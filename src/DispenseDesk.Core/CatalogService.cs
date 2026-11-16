using DispenseDesk.Data;
using DispenseDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DispenseDesk.Core;

public class CatalogService(IDbContextFactory<DispenseDeskDbContext> dbFactory)
{
    /// <summary>Exact barcode match when the term is all digits (a scan), otherwise a name search.</summary>
    public async Task<IReadOnlyList<Product>> SearchAsync(string? term, CancellationToken ct = default)
    {
        term = term?.Trim() ?? string.Empty;
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var query = db.Products.AsNoTracking().Include(p => p.Batches).Where(p => p.IsActive);

        if (term.Length > 0 && term.All(char.IsDigit))
            query = query.Where(p => p.Barcode == term);
        else if (term.Length > 0)
            query = query.Where(p => EF.Functions.Like(p.Name, $"%{QueryText.EscapeLike(term)}%", QueryText.LikeEscape));

        return await query.OrderBy(p => p.Name).Take(50).ToListAsync(ct);
    }
}

internal static class QueryText
{
    public const string LikeEscape = "\\";

    /// <summary>Stops "%" or "_" typed by a user acting as wildcards.</summary>
    public static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
