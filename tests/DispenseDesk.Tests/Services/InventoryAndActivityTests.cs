using DispenseDesk.Core;
using DispenseDesk.Domain;
using DispenseDesk.Domain.Entities;
using DispenseDesk.Tests.Support;

namespace DispenseDesk.Tests.Services;

public class InventoryServiceTests
{
    [Fact]
    public async Task Stock_report_flags_low_stock_and_excludes_expired_units()
    {
        using var db = new TestDatabase();
        var stock = await new InventoryService(db.Factory, db.Clock).GetStockAsync();

        var atorvastatin = stock.Single(s => s.Name.StartsWith("Atorvastatin"));
        Assert.True(atorvastatin.NeedsReorder); // 40 on hand, reorder at 60

        var amoxicillin = stock.Single(s => s.Name.StartsWith("Amoxicillin"));
        Assert.Equal(75, amoxicillin.UsableQuantity);
        Assert.Equal(10, amoxicillin.ExpiredQuantity);
        Assert.Equal(db.Clock.LocalToday().AddDays(20), amoxicillin.NextExpiry);
    }

    [Fact]
    public async Task Expiry_report_lists_expired_and_soon_to_expire_batches()
    {
        using var db = new TestDatabase();
        var batches = await new InventoryService(db.Factory, db.Clock).GetExpiringBatchesAsync(90);

        Assert.Collection(batches,
            b => { Assert.Equal("AM0912", b.BatchNumber); Assert.True(b.IsExpired); Assert.Equal(-1, b.DaysLeft); },
            b => { Assert.Equal("AM1004", b.BatchNumber); Assert.Equal(20, b.DaysLeft); });
    }

    [Fact]
    public async Task Receiving_a_new_batch_adds_stock()
    {
        using var db = new TestDatabase();
        var service = new InventoryService(db.Factory, db.Clock);
        var product = db.Product("Atorvastatin");

        await service.ReceiveStockAsync(product.Id, " at8000 ", db.Clock.LocalToday().AddMonths(18), 60);

        var batches = db.Product("Atorvastatin").Batches;
        Assert.Equal(100, batches.Sum(b => b.Quantity));
        Assert.Contains(batches, b => b.BatchNumber == "AT8000");
    }

    [Fact]
    public async Task Receiving_more_of_an_existing_batch_tops_it_up()
    {
        using var db = new TestDatabase();
        var service = new InventoryService(db.Factory, db.Clock);
        var product = db.Product("Atorvastatin");
        var batch = product.Batches.Single();

        await service.ReceiveStockAsync(product.Id, batch.BatchNumber, batch.ExpiryDate, 10);

        Assert.Equal(50, db.Product("Atorvastatin").Batches.Single().Quantity);
    }

    [Fact]
    public async Task Existing_batch_number_with_a_different_expiry_is_rejected()
    {
        using var db = new TestDatabase();
        var service = new InventoryService(db.Factory, db.Clock);
        var product = db.Product("Atorvastatin");
        var batch = product.Batches.Single();

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.ReceiveStockAsync(product.Id, batch.BatchNumber, batch.ExpiryDate.AddMonths(1), 10));
        Assert.Contains("already recorded", ex.Message);
    }

    [Theory]
    [InlineData("", 10, 30)]
    [InlineData("X1", 0, 30)]
    [InlineData("X1", 10, 0)]   // expiring today counts as already expired for receiving
    public async Task Invalid_receipts_are_rejected(string batchNumber, int qty, int daysToExpiry)
    {
        using var db = new TestDatabase();
        var service = new InventoryService(db.Factory, db.Clock);

        await Assert.ThrowsAsync<DomainException>(() => service.ReceiveStockAsync(
            db.Product("Atorvastatin").Id, batchNumber, db.Clock.LocalToday().AddDays(daysToExpiry), qty));
    }

    [Fact]
    public async Task Write_off_zeroes_expired_batches_only()
    {
        using var db = new TestDatabase();
        var service = new InventoryService(db.Factory, db.Clock);

        Assert.Equal(10, await service.WriteOffExpiredAsync());
        Assert.Equal(0, await service.WriteOffExpiredAsync());
        Assert.Equal(75, db.Product("Amoxicillin").Batches.Sum(b => b.Quantity));
    }
}

public class ActivityServiceTests
{
    [Fact]
    public async Task Today_summary_counts_sales_and_dispenses_in_local_time()
    {
        using var db = new TestDatabase();
        await new SaleService(db.Factory, db.Clock).CheckoutAsync(
            new CheckoutRequest([new(db.Product("Paracetamol").Id, 2)], PaymentMethod.Card, 0m));
        await new DispenseService(db.Factory, db.Clock, new()).DispenseAsync(db.Prescription("Nguyen", "Metformin").Id, "JD");

        var activity = new ActivityService(db.Factory, db.Clock);
        var today = await activity.GetTodayAsync();

        Assert.Equal(1, today.SalesCount);
        Assert.Equal(8.50m, today.SalesTotal);
        Assert.Equal(1, today.DispenseCount);
        Assert.Equal(7.70m, today.DispenseCharges);

        // Next local day: nothing yet.
        db.Clock.UtcNow = db.Clock.UtcNow.AddDays(1);
        Assert.Equal(0, (await activity.GetTodayAsync()).SalesCount);

        var log = await activity.GetRecentAsync();
        Assert.Equal("Dispense", log[0].Category); // newest first
    }
}
