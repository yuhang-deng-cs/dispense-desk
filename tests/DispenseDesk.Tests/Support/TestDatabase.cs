using DispenseDesk.Data;
using DispenseDesk.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DispenseDesk.Tests.Support;

/// <summary>
/// A real relational database (SQLite in memory) per test, so tests exercise actual SQL, constraints
/// and concurrency tokens, unlike the EF InMemory provider. The connection stays open for the
/// lifetime of the test because an in-memory SQLite database disappears when it closes.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<DispenseDeskDbContext> _options;

    public TestDatabase(FixedClock? clock = null, bool seed = true, params IInterceptor[] interceptors)
    {
        Clock = clock ?? FixedClock.Default();
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<DispenseDeskDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(interceptors)
            .Options;

        using var db = CreateContext();
        db.Database.EnsureCreated();
        if (seed)
            DemoDataSeeder.SeedIfEmptyAsync(db, Clock).GetAwaiter().GetResult();

        Factory = new ContextFactory(this);
    }

    public FixedClock Clock { get; }
    public IDbContextFactory<DispenseDeskDbContext> Factory { get; }

    public DispenseDeskDbContext CreateContext() => new(_options);

    public Product Product(string namePrefix)
    {
        using var db = CreateContext();
        return db.Products.AsNoTracking().Include(p => p.Batches).AsEnumerable()
            .Single(p => p.Name.StartsWith(namePrefix, StringComparison.Ordinal));
    }

    public Prescription Prescription(string patientLastName, string productPrefix, Func<Prescription, bool>? extra = null)
    {
        using var db = CreateContext();
        return db.Prescriptions.AsNoTracking()
            .Include(p => p.Patient).Include(p => p.Product).Include(p => p.Dispenses)
            .AsEnumerable()
            .Single(p => p.Patient!.LastName == patientLastName
                         && p.Product!.Name.StartsWith(productPrefix, StringComparison.Ordinal)
                         && (extra?.Invoke(p) ?? true));
    }

    public void Dispose() => _connection.Dispose();

    private sealed class ContextFactory(TestDatabase owner) : IDbContextFactory<DispenseDeskDbContext>
    {
        public DispenseDeskDbContext CreateDbContext() => owner.CreateContext();
    }
}
