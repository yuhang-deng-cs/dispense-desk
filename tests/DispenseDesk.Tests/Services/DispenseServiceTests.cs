using DispenseDesk.Core;
using DispenseDesk.Domain;
using DispenseDesk.Domain.Dispensing;
using DispenseDesk.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace DispenseDesk.Tests.Services;

public class DispenseServiceTests
{
    private static DispenseService Service(TestDatabase db) => new(db.Factory, db.Clock, new PbsSettings());

    [Fact]
    public async Task Dispensing_takes_stock_FEFO_skipping_the_expired_batch()
    {
        using var db = new TestDatabase();
        var rx = db.Prescription("Bennett", "Amoxicillin");

        var result = await Service(db).DispenseAsync(rx.Id, "jd");

        // AM0912 expired yesterday; AM1004 (15, expires in 20 days) is used up first, then AM1188.
        Assert.Collection(result.Allocations,
            a => { Assert.Equal("AM1004", a.BatchNumber); Assert.Equal(15, a.Quantity); },
            a => { Assert.Equal("AM1188", a.BatchNumber); Assert.Equal(5, a.Quantity); });

        var batches = db.Product("Amoxicillin").Batches.ToDictionary(b => b.BatchNumber, b => b.Quantity);
        Assert.Equal(10, batches["AM0912"]);
        Assert.Equal(0, batches["AM1004"]);
        Assert.Equal(55, batches["AM1188"]);
    }

    [Fact]
    public async Task Dispensing_records_supply_charge_label_and_audit()
    {
        using var db = new TestDatabase();
        var rx = db.Prescription("Bennett", "Amoxicillin");

        var result = await Service(db).DispenseAsync(rx.Id, "jd");

        Assert.Equal(1, result.SupplyNumber);
        Assert.Equal(0, result.SuppliesRemaining);
        Assert.Equal(16.20m, result.PatientCharge); // dispensed price is under the co-payment
        Assert.False(result.PbsSubsidised);
        Assert.Contains("BENNETT, O.", result.LabelText);
        Assert.Contains("approx. 6 days", result.LabelText);

        var saved = db.Prescription("Bennett", "Amoxicillin");
        Assert.Equal(1, saved.SuppliesDispensed);
        Assert.Single(saved.Dispenses);
        await using var ctx = db.CreateContext();
        Assert.Contains(await ctx.AuditEntries.ToListAsync(), a => a.Category == "Dispense" && a.Message.Contains("by JD"));
    }

    [Fact]
    public async Task Concession_patient_pays_concession_co_payment()
    {
        using var db = new TestDatabase();
        var rx = db.Prescription("Nguyen", "Metformin");

        var result = await Service(db).DispenseAsync(rx.Id, "JD");

        Assert.Equal(7.70m, result.PatientCharge);
        Assert.True(result.PbsSubsidised);
    }

    [Fact]
    public async Task General_patient_repeat_pays_general_co_payment()
    {
        using var db = new TestDatabase();
        var rx = db.Prescription("Bennett", "Atorvastatin"); // 2 of 6 supplies already dispensed

        var result = await Service(db).DispenseAsync(rx.Id, "JD");

        Assert.Equal(3, result.SupplyNumber);
        Assert.Equal(25.00m, result.PatientCharge);
        Assert.Contains("Supply 3 of 6 (3 repeats left)", result.LabelText);
    }

    [Theory]
    [InlineData("Nguyen", "Atorvastatin", "expired")]  // written 400 days ago
    [InlineData("Walker", "Amoxicillin", "No repeats")]
    public async Task Blocked_scripts_are_refused_and_nothing_changes(string patient, string product, string reason)
    {
        using var db = new TestDatabase();
        var rx = db.Prescription(patient, product);
        var stockBefore = db.Product(product).Batches.Sum(b => b.Quantity);

        var ex = await Assert.ThrowsAsync<DomainException>(() => Service(db).DispenseAsync(rx.Id, "JD"));

        Assert.Contains(reason, ex.Message);
        Assert.Equal(stockBefore, db.Product(product).Batches.Sum(b => b.Quantity));
    }

    [Fact]
    public async Task S8_script_older_than_6_months_is_refused()
    {
        using var db = new TestDatabase();
        var old = db.Prescription("O'Connor", "Oxycodone", p => p.RepeatsAuthorised == 1);   // 200 days old
        var recent = db.Prescription("O'Connor", "Oxycodone", p => p.RepeatsAuthorised == 0); // 10 days old

        await Assert.ThrowsAsync<DomainException>(() => Service(db).DispenseAsync(old.Id, "JD"));
        var result = await Service(db).DispenseAsync(recent.Id, "JD");
        Assert.Equal(7.70m, result.PatientCharge);
    }

    [Theory]
    [InlineData("")]
    [InlineData("J")]
    [InlineData("J1")]
    [InlineData("ABCD")]
    public async Task Pharmacist_initials_are_required(string initials)
    {
        using var db = new TestDatabase();
        var rx = db.Prescription("Bennett", "Amoxicillin");

        await Assert.ThrowsAsync<DomainException>(() => Service(db).DispenseAsync(rx.Id, initials));
    }

    [Fact]
    public async Task Prescription_list_explains_why_each_blocked_script_cannot_be_dispensed()
    {
        using var db = new TestDatabase();
        var liam = db.Prescription("Nguyen", "Metformin").PatientId;

        var scripts = await Service(db).GetPrescriptionsAsync(liam);

        Assert.Equal(2, scripts.Count);
        Assert.True(scripts.Single(s => s.ProductName.StartsWith("Metformin")).CanDispense);
        Assert.Contains("expired", scripts.Single(s => s.ProductName.StartsWith("Atorvastatin")).BlockedReason);
    }

    [Fact]
    public async Task Patient_search_matches_first_or_last_name_case_insensitively()
    {
        using var db = new TestDatabase();

        Assert.Equal("Nguyen", Assert.Single(await Service(db).SearchPatientsAsync("NGU")).LastName);
        Assert.Equal("Grace", Assert.Single(await Service(db).SearchPatientsAsync("grace")).FirstName);
        Assert.Equal(4, (await Service(db).SearchPatientsAsync("")).Count);
        Assert.Empty(await Service(db).SearchPatientsAsync("%")); // LIKE wildcards are escaped
    }

    [Fact]
    public async Task Same_script_dispensed_at_two_terminals_only_succeeds_once()
    {
        var otherTerminal = new SimulateOtherTerminal();
        using var db = new TestDatabase(interceptors: otherTerminal);
        var rx = db.Prescription("Nguyen", "Metformin");

        otherTerminal.Arm($"UPDATE Prescriptions SET SuppliesDispensed = SuppliesDispensed + 1, Version = Version + 1 WHERE Id = {rx.Id}");

        var ex = await Assert.ThrowsAsync<DomainException>(() => Service(db).DispenseAsync(rx.Id, "JD"));

        Assert.Equal(DispenseService.ConcurrencyMessage, ex.Message);
        await using var ctx = db.CreateContext();
        Assert.Empty(await ctx.DispenseRecords.ToListAsync());
        Assert.Equal(180, db.Product("Metformin").Batches.Single().Quantity);
    }
}
