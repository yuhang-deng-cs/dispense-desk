using DispenseDesk.Core;
using DispenseDesk.Data;
using DispenseDesk.Domain.Dispensing;
using DispenseDesk.Domain.Entities;
using DispenseDesk.Tests.Support;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace DispenseDesk.Tests.SqlServer;

/// <summary>
/// Same flows against real SQL Server, through the checked-in EF migrations (the production path).
/// Each test creates its own throwaway database and drops it afterwards.
/// </summary>
public sealed class SqlServerTests : IAsyncLifetime
{
    private readonly FixedClock _clock = FixedClock.Default();
    private DatabaseOptions _options = null!;
    private IDbContextFactory<DispenseDeskDbContext> _factory = null!;

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable(SqlServerFactAttribute.EnvironmentVariable);
        if (string.IsNullOrWhiteSpace(server))
            return;

        var builder = new SqlConnectionStringBuilder(server) { InitialCatalog = $"DispenseDeskTest_{Guid.NewGuid():N}" };
        _options = new DatabaseOptions { Provider = DatabaseProvider.SqlServer, ConnectionString = builder.ConnectionString };
        var dbOptions = new DbContextOptionsBuilder<DispenseDeskDbContext>();
        DatabaseSetup.Configure(dbOptions, _options);
        _factory = new PooledDbContextFactory<DispenseDeskDbContext>(dbOptions.Options);

        await DatabaseSetup.InitialiseAsync(_factory, _options, _clock);
    }

    public async Task DisposeAsync()
    {
        if (_factory is null)
            return;
        await using var db = await _factory.CreateDbContextAsync();
        await db.Database.EnsureDeletedAsync();
    }

    [SqlServerFact]
    public async Task Migrations_create_the_schema_and_no_model_changes_are_pending()
    {
        await using var db = await _factory.CreateDbContextAsync();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges(), "Run 'dotnet ef migrations add' - the model has changed.");
        Assert.Equal(12, await db.Products.CountAsync());
    }

    [SqlServerFact]
    public async Task Dispense_and_sale_work_end_to_end()
    {
        var dispense = new DispenseService(_factory, _clock, new PbsSettings());
        var sales = new SaleService(_factory, _clock);

        int rxId;
        int paracetamolId;
        await using (var db = await _factory.CreateDbContextAsync())
        {
            rxId = await db.Prescriptions.Where(p => p.Patient!.LastName == "Bennett" && p.Product!.Name.StartsWith("Amoxicillin"))
                .Select(p => p.Id).SingleAsync();
            paracetamolId = await db.Products.Where(p => p.Name.StartsWith("Paracetamol")).Select(p => p.Id).SingleAsync();
        }

        var result = await dispense.DispenseAsync(rxId, "JD");
        Assert.Equal(["AM1004", "AM1188"], result.Allocations.Select(a => a.BatchNumber));

        var sale = await sales.CheckoutAsync(new CheckoutRequest([new(paracetamolId, 3)], PaymentMethod.Cash, 20m));
        Assert.Equal(12.75m, sale.AmountDue);
        Assert.Equal(7.25m, sale.Change);
    }

    [SqlServerFact]
    public async Task Check_constraint_stops_negative_stock_even_if_code_has_a_bug()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var batch = await db.StockBatches.FirstAsync();
        batch.Quantity = -1;

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
