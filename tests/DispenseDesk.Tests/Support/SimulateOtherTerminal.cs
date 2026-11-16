using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DispenseDesk.Tests.Support;

/// <summary>
/// Reproduces a race deterministically: just before our SaveChanges runs, executes a SQL statement
/// as if another till had updated the same rows. Fires once, only after <see cref="Arm"/>.
/// </summary>
public sealed class SimulateOtherTerminal : SaveChangesInterceptor
{
    private string? _sql;

    public void Arm(string sql) => _sql = sql;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (_sql is { } sql && eventData.Context is { } context)
        {
            _sql = null;
            await context.Database.ExecuteSqlRawAsync(sql, cancellationToken);
        }
        return result;
    }
}
