using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DispenseDesk.Data;

public enum DatabaseProvider
{
    Sqlite,
    SqlServer,
}

public sealed class DatabaseOptions
{
    public DatabaseProvider Provider { get; set; } = DatabaseProvider.Sqlite;
    public string ConnectionString { get; set; } = "Data Source=dispensedesk.db";
    public bool SeedDemoData { get; set; } = true;
}

public static class DatabaseSetup
{
    public static void Configure(DbContextOptionsBuilder builder, DatabaseOptions options)
    {
        switch (options.Provider)
        {
            case DatabaseProvider.SqlServer:
                builder.UseSqlServer(options.ConnectionString, sql => sql.EnableRetryOnFailure());
                break;
            case DatabaseProvider.Sqlite:
                builder.UseSqlite(options.ConnectionString);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(options), options.Provider, "Unknown database provider.");
        }
    }

    /// <summary>
    /// Registers a DbContext factory rather than a single DbContext. A desktop app lives for hours;
    /// one long-lived context would cache stale rows and grow without bound, so each operation
    /// creates a short-lived context instead.
    /// </summary>
    public static IServiceCollection AddDispenseDeskData(this IServiceCollection services, DatabaseOptions options)
    {
        services.AddSingleton(options);
        services.AddDbContextFactory<DispenseDeskDbContext>(b => Configure(b, options));
        return services;
    }

    /// <summary>
    /// SQL Server: apply EF migrations (the production path). SQLite (demo / tests): create the schema
    /// straight from the model, because the checked-in migrations are SQL Server specific.
    /// </summary>
    public static async Task InitialiseAsync(
        IDbContextFactory<DispenseDeskDbContext> factory,
        DatabaseOptions options,
        TimeProvider clock,
        CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        if (options.Provider == DatabaseProvider.SqlServer)
            await db.Database.MigrateAsync(ct);
        else
            await db.Database.EnsureCreatedAsync(ct);

        if (options.SeedDemoData)
            await DemoDataSeeder.SeedIfEmptyAsync(db, clock, ct);
    }
}
