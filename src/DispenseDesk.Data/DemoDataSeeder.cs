using DispenseDesk.Domain;
using DispenseDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DispenseDesk.Data;

/// <summary>
/// Fictitious demo data. Dates are relative to "today" so the demo always has an expired batch,
/// a batch about to expire, an expired script, a script with no repeats left, and low stock.
/// </summary>
public static class DemoDataSeeder
{
    public static async Task SeedIfEmptyAsync(DispenseDeskDbContext db, TimeProvider clock, CancellationToken ct = default)
    {
        if (await db.Products.AnyAsync(ct))
            return;

        var today = clock.LocalToday();

        Product P(string barcode, string name, ProductCategory cat, PoisonSchedule sched, decimal price,
            bool gstFree, int reorder, decimal? pbs = null) => new()
        {
            Barcode = barcode,
            Name = name,
            Category = cat,
            Schedule = sched,
            RetailPrice = price,
            GstFree = gstFree,
            ReorderLevel = reorder,
            PbsListed = pbs.HasValue,
            PbsDispensedPrice = pbs,
        };

        static StockBatch B(string number, DateOnly expiry, int qty) =>
            new() { BatchNumber = number, ExpiryDate = expiry, Quantity = qty };

        var paracetamol = P("9300001000011", "Paracetamol 500mg tablets (20)", ProductCategory.OverTheCounter, PoisonSchedule.Unscheduled, 4.25m, false, 20);
        var ibuprofen = P("9300001000028", "Ibuprofen 200mg tablets (24)", ProductCategory.OverTheCounter, PoisonSchedule.PharmacyMedicine, 6.99m, true, 15);
        var loratadine = P("9300001000035", "Loratadine 10mg tablets (30)", ProductCategory.OverTheCounter, PoisonSchedule.PharmacyMedicine, 14.99m, true, 10);
        var salbutamol = P("9300001000042", "Salbutamol 100mcg inhaler (200 doses)", ProductCategory.OverTheCounter, PoisonSchedule.PharmacistOnly, 12.49m, true, 10);
        var amoxicillin = P("9300001000059", "Amoxicillin 500mg capsules", ProductCategory.Medicine, PoisonSchedule.PrescriptionOnly, 19.95m, true, 40, pbs: 16.20m);
        var atorvastatin = P("9300001000066", "Atorvastatin 40mg tablets", ProductCategory.Medicine, PoisonSchedule.PrescriptionOnly, 38.95m, true, 60, pbs: 32.50m);
        var metformin = P("9300001000073", "Metformin XR 1000mg tablets", ProductCategory.Medicine, PoisonSchedule.PrescriptionOnly, 31.50m, true, 60, pbs: 28.10m);
        var oxycodone = P("9300001000080", "Oxycodone 5mg tablets", ProductCategory.Medicine, PoisonSchedule.ControlledDrug, 34.95m, true, 20, pbs: 30.40m);
        var sildenafil = P("9300001000097", "Sildenafil 50mg tablets", ProductCategory.Medicine, PoisonSchedule.PrescriptionOnly, 39.95m, true, 8);
        var lipBalm = P("9300001000103", "Lip balm 4.5g", ProductCategory.Retail, PoisonSchedule.Unscheduled, 5.49m, false, 10);
        var toothbrush = P("9300001000110", "Toothbrush, soft", ProductCategory.Retail, PoisonSchedule.Unscheduled, 3.95m, false, 10);
        var handCream = P("9300001000127", "Hand cream 100ml", ProductCategory.Retail, PoisonSchedule.Unscheduled, 8.95m, false, 6);

        paracetamol.Batches = [B("PA2401", today.AddMonths(14), 48)];
        ibuprofen.Batches = [B("IB2398", today.AddMonths(9), 30)];
        loratadine.Batches = [B("LO1177", today.AddMonths(11), 12)];
        salbutamol.Batches = [B("SA5520", today.AddMonths(16), 18)];
        // FEFO demo: one expired batch, one about to expire, one long-dated.
        amoxicillin.Batches =
        [
            B("AM0912", today.AddDays(-1), 10),
            B("AM1004", today.AddDays(20), 15),
            B("AM1188", today.AddMonths(13), 60),
        ];
        atorvastatin.Batches = [B("AT7710", today.AddMonths(8), 40)]; // below reorder level of 60
        metformin.Batches = [B("ME3301", today.AddMonths(18), 180)];
        oxycodone.Batches = [B("OX0450", today.AddMonths(10), 40)];
        sildenafil.Batches = [B("SI2209", today.AddMonths(24), 16)];
        lipBalm.Batches = [B("LB0001", today.AddMonths(30), 25)];
        toothbrush.Batches = [B("TB0001", today.AddYears(5), 40)];
        handCream.Batches = [B("HC0003", today.AddMonths(20), 4)];

        db.Products.AddRange(paracetamol, ibuprofen, loratadine, salbutamol, amoxicillin, atorvastatin,
            metformin, oxycodone, sildenafil, lipBalm, toothbrush, handCream);

        var drMitchell = new Prescriber { Name = "Dr Sarah Mitchell", PrescriberNumber = "2345671" };
        var drPatel = new Prescriber { Name = "Dr Arjun Patel", PrescriberNumber = "3456782" };

        var olivia = new Patient { FirstName = "Olivia", LastName = "Bennett", DateOfBirth = new DateOnly(1988, 4, 12), MedicareNumber = "2950123451" };
        var liam = new Patient { FirstName = "Liam", LastName = "Nguyen", DateOfBirth = new DateOnly(1951, 9, 3), MedicareNumber = "2950234562", ConcessionCardNumber = "309876543A" };
        var grace = new Patient { FirstName = "Grace", LastName = "O'Connor", DateOfBirth = new DateOnly(1974, 1, 27), MedicareNumber = "2950345673", ConcessionCardNumber = "308765432B" };
        var ethan = new Patient { FirstName = "Ethan", LastName = "Walker", DateOfBirth = new DateOnly(1995, 11, 30), MedicareNumber = "2950456784" };

        Prescription Rx(Patient pt, Prescriber dr, Product prod, string directions, decimal perDay, int qty,
            int repeats, int writtenDaysAgo, int dispensed = 0) => new()
        {
            Patient = pt,
            Prescriber = dr,
            Product = prod,
            Directions = directions,
            DosesPerDay = perDay,
            QuantityPerSupply = qty,
            RepeatsAuthorised = repeats,
            SuppliesDispensed = dispensed,
            DateWritten = today.AddDays(-writtenDaysAgo),
        };

        db.Prescriptions.AddRange(
            Rx(olivia, drMitchell, amoxicillin, "Take ONE capsule three times a day until all taken.", 3, 20, 0, 2),
            Rx(olivia, drMitchell, atorvastatin, "Take ONE tablet at night.", 1, 30, 5, 100, dispensed: 2),
            Rx(liam, drPatel, metformin, "Take TWO tablets with the evening meal.", 2, 60, 5, 30),
            Rx(liam, drPatel, atorvastatin, "Take ONE tablet at night.", 1, 30, 5, 400, dispensed: 4),
            Rx(grace, drPatel, oxycodone, "Take ONE tablet every 6 hours when required for pain.", 4, 20, 0, 10),
            Rx(grace, drPatel, oxycodone, "Take ONE tablet every 6 hours when required for pain.", 4, 20, 1, 200),
            Rx(ethan, drMitchell, sildenafil, "Take ONE tablet as directed.", 0, 4, 3, 45),
            Rx(ethan, drMitchell, amoxicillin, "Take ONE capsule three times a day until all taken.", 3, 20, 0, 60, dispensed: 1));

        db.AuditEntries.Add(new AuditEntry
        {
            AtUtc = clock.GetUtcNow().UtcDateTime,
            Category = "System",
            Message = "Demo data loaded.",
        });

        await db.SaveChangesAsync(ct);
    }
}
