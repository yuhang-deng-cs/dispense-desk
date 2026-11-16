using System.Globalization;
using DispenseDesk.Data;
using DispenseDesk.Domain;
using DispenseDesk.Domain.Dispensing;
using DispenseDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DispenseDesk.Core;

public sealed record PrescriptionSummary(
    int Id,
    string ProductName,
    PoisonSchedule Schedule,
    string Directions,
    int QuantityPerSupply,
    int SuppliesDispensed,
    int TotalSupplies,
    DateOnly DateWritten,
    DateOnly ExpiryDate,
    string PrescriberName,
    string? BlockedReason)
{
    public bool CanDispense => BlockedReason is null;
    public string ScheduleCode => Schedule.Code();
    public string SuppliesText => $"{SuppliesDispensed} of {TotalSupplies} dispensed";
}

public sealed record AllocationSummary(string BatchNumber, DateOnly ExpiryDate, int Quantity);

public sealed record DispenseResult(
    int DispenseRecordId,
    int SupplyNumber,
    int SuppliesRemaining,
    decimal PatientCharge,
    bool PbsSubsidised,
    string LabelText,
    IReadOnlyList<AllocationSummary> Allocations);

public class DispenseService(
    IDbContextFactory<DispenseDeskDbContext> dbFactory,
    TimeProvider clock,
    PbsSettings pbsSettings)
{
    public const string ConcurrencyMessage =
        "This prescription or its stock was updated at another terminal. Nothing was dispensed - please reload and try again.";

    public async Task<IReadOnlyList<Patient>> SearchPatientsAsync(string? term, CancellationToken ct = default)
    {
        term = term?.Trim() ?? string.Empty;
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var query = db.Patients.AsNoTracking();
        if (term.Length > 0)
        {
            var pattern = $"%{QueryText.EscapeLike(term)}%";
            query = query.Where(p =>
                EF.Functions.Like(p.LastName, pattern, QueryText.LikeEscape) ||
                EF.Functions.Like(p.FirstName, pattern, QueryText.LikeEscape));
        }

        return await query.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).Take(50).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PrescriptionSummary>> GetPrescriptionsAsync(int patientId, CancellationToken ct = default)
    {
        var today = clock.LocalToday();
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var scripts = await db.Prescriptions.AsNoTracking()
            .Include(p => p.Product)
            .Include(p => p.Prescriber)
            .Where(p => p.PatientId == patientId)
            .OrderByDescending(p => p.DateWritten)
            .ToListAsync(ct);

        return scripts.Select(p => new PrescriptionSummary(
            p.Id,
            p.Product!.Name,
            p.Product.Schedule,
            p.Directions,
            p.QuantityPerSupply,
            p.SuppliesDispensed,
            p.TotalSuppliesAuthorised,
            p.DateWritten,
            PrescriptionRules.ExpiryDate(p.DateWritten, p.Product.Schedule),
            p.Prescriber!.Name,
            PrescriptionRules.WhyCannotDispense(p, p.Product.Schedule, today))).ToList();
    }

    public async Task<DispenseResult> DispenseAsync(int prescriptionId, string pharmacistInitials, CancellationToken ct = default)
    {
        var initials = pharmacistInitials?.Trim().ToUpperInvariant() ?? string.Empty;
        if (initials.Length is < 2 or > 3 || !initials.All(char.IsLetter))
            throw new DomainException("Enter the dispensing pharmacist's initials (2-3 letters).");

        var today = clock.LocalToday();
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var rx = await db.Prescriptions
            .Include(p => p.Patient)
            .Include(p => p.Prescriber)
            .Include(p => p.Product).ThenInclude(p => p!.Batches)
            .SingleOrDefaultAsync(p => p.Id == prescriptionId, ct)
            ?? throw new DomainException($"Prescription {prescriptionId} was not found.");

        var product = rx.Product!;
        var blocked = PrescriptionRules.WhyCannotDispense(rx, product.Schedule, today);
        if (blocked is not null)
            throw new DomainException(blocked);

        var allocations = BatchAllocator.Allocate(product.Batches, rx.QuantityPerSupply, today);
        BatchAllocator.Apply(allocations);

        rx.SuppliesDispensed++;
        var supplyNumber = rx.SuppliesDispensed;
        var charge = PbsPricing.ChargeFor(product, rx.Patient!, pbsSettings);
        var label = LabelFormatter.Format(rx, rx.Patient!, rx.Prescriber!, product, supplyNumber, today, initials);

        var record = new DispenseRecord
        {
            DispensedAtUtc = clock.GetUtcNow().UtcDateTime,
            SupplyNumber = supplyNumber,
            Quantity = rx.QuantityPerSupply,
            PatientCharge = charge.Amount,
            PbsSubsidised = charge.PbsSubsidised,
            PharmacistInitials = initials,
            LabelText = label,
            Allocations = allocations.Select(a => new DispenseAllocation
            {
                StockBatchId = a.Batch.Id,
                BatchNumber = a.Batch.BatchNumber,
                ExpiryDate = a.Batch.ExpiryDate,
                Quantity = a.Quantity,
            }).ToList(),
        };
        rx.Dispenses.Add(record);
        db.Audit(clock, "Dispense", string.Create(CultureInfo.InvariantCulture,
            $"Rx {rx.Id}: {product.Name} x{rx.QuantityPerSupply} for {rx.Patient!.FullName} (supply {supplyNumber} of {rx.TotalSuppliesAuthorised}) by {initials}."));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new DomainException(ConcurrencyMessage);
        }

        return new DispenseResult(
            record.Id,
            supplyNumber,
            rx.SuppliesRemaining,
            charge.Amount,
            charge.PbsSubsidised,
            label,
            allocations.Select(a => new AllocationSummary(a.Batch.BatchNumber, a.Batch.ExpiryDate, a.Quantity)).ToList());
    }
}
