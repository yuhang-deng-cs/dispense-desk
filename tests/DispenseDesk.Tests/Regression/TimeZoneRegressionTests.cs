using DispenseDesk.Core;
using DispenseDesk.Domain;
using DispenseDesk.Domain.Dispensing;
using DispenseDesk.Domain.Entities;
using DispenseDesk.Tests.Support;

namespace DispenseDesk.Tests.Regression;

/// <summary>
/// docs/DEBUGGING.md, case 3: between midnight and 10am in Brisbane the UTC date is still yesterday.
/// Using the UTC date for expiry checks let a batch that expired yesterday be dispensed every morning.
/// </summary>
public class TimeZoneRegressionTests
{
    [Fact]
    public void Local_today_is_the_Brisbane_date_not_the_UTC_date()
    {
        var clock = FixedClock.AtBrisbane(2026, 11, 17, hour: 8);

        Assert.Equal(new DateOnly(2026, 11, 16), DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
        Assert.Equal(new DateOnly(2026, 11, 17), clock.LocalToday());
    }

    [Fact]
    public async Task Batch_that_expired_yesterday_is_not_dispensed_at_8am()
    {
        // Seeded on 17 Nov, so batch AM0912 expired on 16 Nov - which is still "today" in UTC at 8am.
        var clock = FixedClock.AtBrisbane(2026, 11, 17, hour: 8);
        using var db = new TestDatabase(clock);
        var service = new DispenseService(db.Factory, clock, new PbsSettings());

        var result = await service.DispenseAsync(db.Prescription("Bennett", "Amoxicillin").Id, "JD");

        Assert.DoesNotContain(result.Allocations, a => a.BatchNumber == "AM0912");
        Assert.Equal("AM1004", result.Allocations[0].BatchNumber);
    }

    [Fact]
    public async Task Batch_expiring_today_can_still_be_sold_late_in_the_evening()
    {
        var clock = FixedClock.AtBrisbane(2026, 11, 17, hour: 23, minute: 30);
        using var db = new TestDatabase(clock, seed: false);
        await using (var ctx = db.CreateContext())
        {
            ctx.Products.Add(new Product
            {
                Barcode = "1",
                Name = "Test item",
                Schedule = PoisonSchedule.PharmacyMedicine,
                RetailPrice = 5m,
                GstFree = true,
                Batches = [new() { BatchNumber = "T1", ExpiryDate = new DateOnly(2026, 11, 17), Quantity = 1 }],
            });
            await ctx.SaveChangesAsync();
        }

        var sale = await new SaleService(db.Factory, clock).CheckoutAsync(
            new CheckoutRequest([new(db.Product("Test item").Id, 1)], PaymentMethod.Card, 0m));

        Assert.Equal(5m, sale.AmountDue);
    }
}
