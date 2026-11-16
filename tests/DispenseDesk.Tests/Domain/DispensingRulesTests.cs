using DispenseDesk.Domain;
using DispenseDesk.Domain.Dispensing;
using DispenseDesk.Domain.Entities;

namespace DispenseDesk.Tests.Domain;

public class PrescriptionRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 17);

    private static Prescription Rx(DateOnly written, int repeats = 2, int dispensed = 0, bool cancelled = false) => new()
    {
        Directions = "Take ONE daily.",
        DateWritten = written,
        RepeatsAuthorised = repeats,
        SuppliesDispensed = dispensed,
        QuantityPerSupply = 30,
        IsCancelled = cancelled,
    };

    [Fact]
    public void Valid_script_can_be_dispensed() =>
        Assert.Null(PrescriptionRules.WhyCannotDispense(Rx(Today.AddDays(-10)), PoisonSchedule.PrescriptionOnly, Today));

    [Fact]
    public void S4_script_is_valid_on_its_12_month_expiry_date_but_not_the_day_after()
    {
        var written = new DateOnly(2025, 11, 17);
        Assert.Null(PrescriptionRules.WhyCannotDispense(Rx(written), PoisonSchedule.PrescriptionOnly, Today));
        Assert.Contains("expired", PrescriptionRules.WhyCannotDispense(Rx(written), PoisonSchedule.PrescriptionOnly, Today.AddDays(1)));
    }

    [Fact]
    public void S8_script_expires_after_6_months()
    {
        var written = Today.AddMonths(-7);
        Assert.Null(PrescriptionRules.WhyCannotDispense(Rx(written), PoisonSchedule.PrescriptionOnly, Today));
        Assert.Contains("expired", PrescriptionRules.WhyCannotDispense(Rx(written), PoisonSchedule.ControlledDrug, Today));
    }

    [Fact]
    public void Cannot_dispense_once_all_repeats_are_used()
    {
        var rx = Rx(Today.AddDays(-30), repeats: 2, dispensed: 3);
        Assert.Equal(0, rx.SuppliesRemaining);
        Assert.Contains("No repeats", PrescriptionRules.WhyCannotDispense(rx, PoisonSchedule.PrescriptionOnly, Today));
    }

    [Fact]
    public void Cancelled_and_post_dated_scripts_are_blocked()
    {
        Assert.Contains("cancelled", PrescriptionRules.WhyCannotDispense(Rx(Today, cancelled: true), PoisonSchedule.PrescriptionOnly, Today));
        Assert.Contains("future", PrescriptionRules.WhyCannotDispense(Rx(Today.AddDays(1)), PoisonSchedule.PrescriptionOnly, Today));
    }
}

public class BatchAllocatorTests
{
    private static readonly DateOnly Today = new(2026, 11, 17);

    private static StockBatch Batch(int id, int daysToExpiry, int qty) =>
        new() { Id = id, BatchNumber = $"B{id}", ExpiryDate = Today.AddDays(daysToExpiry), Quantity = qty };

    [Fact]
    public void Picks_the_soonest_expiring_batch_first()
    {
        StockBatch[] batches = [Batch(1, 300, 50), Batch(2, 20, 50)];

        var picked = BatchAllocator.Allocate(batches, 10, Today);

        Assert.Equal("B2", Assert.Single(picked).Batch.BatchNumber);
    }

    [Fact]
    public void Skips_expired_batches_and_splits_across_batches()
    {
        StockBatch[] batches = [Batch(1, -1, 10), Batch(2, 20, 15), Batch(3, 400, 60)];

        var picked = BatchAllocator.Allocate(batches, 20, Today);

        Assert.Collection(picked,
            a => { Assert.Equal("B2", a.Batch.BatchNumber); Assert.Equal(15, a.Quantity); },
            a => { Assert.Equal("B3", a.Batch.BatchNumber); Assert.Equal(5, a.Quantity); });
    }

    [Fact]
    public void A_batch_expiring_today_is_still_usable() =>
        Assert.Single(BatchAllocator.Allocate([Batch(1, 0, 5)], 5, Today));

    [Fact]
    public void Expired_stock_does_not_count_towards_availability()
    {
        StockBatch[] batches = [Batch(1, -1, 100), Batch(2, 30, 3)];

        var ex = Assert.Throws<DomainException>(() => BatchAllocator.Allocate(batches, 5, Today));

        Assert.Contains("need 5, have 3", ex.Message);
    }

    [Fact]
    public void Apply_decrements_the_picked_batches()
    {
        StockBatch[] batches = [Batch(1, 20, 15), Batch(2, 400, 60)];

        BatchAllocator.Apply(BatchAllocator.Allocate(batches, 20, Today));

        Assert.Equal(0, batches[0].Quantity);
        Assert.Equal(55, batches[1].Quantity);
    }
}

public class PbsPricingTests
{
    private static readonly PbsSettings Settings = new() { GeneralCopayment = 25.00m, ConcessionCopayment = 7.70m };
    private static readonly Patient General = new() { FirstName = "A", LastName = "B" };
    private static readonly Patient Concession = new() { FirstName = "C", LastName = "D", ConcessionCardNumber = "123" };

    private static Product Pbs(decimal dispensedPrice) =>
        new() { Barcode = "1", Name = "Med", PbsListed = true, PbsDispensedPrice = dispensedPrice, RetailPrice = 99m };

    [Fact]
    public void General_patient_pays_the_co_payment_when_the_medicine_costs_more()
    {
        var charge = PbsPricing.ChargeFor(Pbs(32.50m), General, Settings);
        Assert.Equal(new PatientCharge(25.00m, PbsSubsidised: true), charge);
    }

    [Fact]
    public void Concession_patient_pays_the_concession_co_payment() =>
        Assert.Equal(7.70m, PbsPricing.ChargeFor(Pbs(32.50m), Concession, Settings).Amount);

    [Fact]
    public void Cheap_PBS_medicine_costs_its_dispensed_price_and_is_not_subsidised()
    {
        var charge = PbsPricing.ChargeFor(Pbs(16.20m), General, Settings);
        Assert.Equal(new PatientCharge(16.20m, PbsSubsidised: false), charge);
    }

    [Fact]
    public void Private_script_is_charged_at_retail_price()
    {
        var product = new Product { Barcode = "1", Name = "Private", RetailPrice = 39.95m };
        Assert.Equal(new PatientCharge(39.95m, PbsSubsidised: false), PbsPricing.ChargeFor(product, Concession, Settings));
    }
}

public class LabelTests
{
    [Theory]
    [InlineData(7, 2, 3)]   // 3.5 days -> 3 full days
    [InlineData(5, 2, 2)]
    [InlineData(30, 1, 30)]
    [InlineData(20, 3, 6)]
    [InlineData(4, 0, 0)]   // "as directed": no daily dose
    public void Days_supply_counts_full_days(int quantity, decimal perDay, int expected) =>
        Assert.Equal(expected, DaysSupply.Calculate(quantity, perDay));

    [Theory]
    [InlineData("Olivia", "Bennett", "BENNETT, O.")]
    [InlineData(" grace ", "o'connor", "O'CONNOR, G.")]
    [InlineData("", "Smith", "SMITH")]
    [InlineData(null, "Smith", "SMITH")]
    public void Patient_name_is_formatted_for_the_label(string? first, string last, string expected) =>
        Assert.Equal(expected, LabelFormatter.PatientLabelName(first, last));

    [Fact]
    public void Label_shows_patient_medicine_directions_supply_and_days()
    {
        var rx = new Prescription
        {
            Id = 42,
            Directions = "Take ONE capsule three times a day.",
            QuantityPerSupply = 20,
            DosesPerDay = 3,
            RepeatsAuthorised = 1,
        };
        var label = LabelFormatter.Format(
            rx,
            new Patient { FirstName = "Olivia", LastName = "Bennett" },
            new Prescriber { Name = "Dr Sarah Mitchell", PrescriberNumber = "1" },
            new Product { Barcode = "1", Name = "Amoxicillin 500mg capsules" },
            supplyNumber: 1,
            dispensedOn: new DateOnly(2026, 11, 17),
            pharmacistInitials: "jd");

        Assert.Contains("BENNETT, O.", label);
        Assert.Contains("17/11/2026", label);
        Assert.Contains("Amoxicillin 500mg capsules  x20", label);
        Assert.Contains("Supply 1 of 2 (1 repeat left)", label);
        Assert.Contains("approx. 6 days", label);
        Assert.Contains("Rx 42   JD", label);
    }
}
