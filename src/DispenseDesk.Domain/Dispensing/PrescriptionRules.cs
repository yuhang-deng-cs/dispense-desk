using DispenseDesk.Domain.Entities;

namespace DispenseDesk.Domain.Dispensing;

public static class PrescriptionRules
{
    /// <summary>
    /// A script can be dispensed up to 12 months after it was written; Schedule 8 (controlled drug)
    /// scripts only for 6 months. Simplified: real rules also vary by state.
    /// </summary>
    public static DateOnly ExpiryDate(DateOnly dateWritten, PoisonSchedule schedule) =>
        dateWritten.AddMonths(schedule == PoisonSchedule.ControlledDrug ? 6 : 12);

    /// <summary>Returns null if the prescription can be dispensed today, otherwise the reason it cannot.</summary>
    public static string? WhyCannotDispense(Prescription prescription, PoisonSchedule schedule, DateOnly today)
    {
        if (prescription.IsCancelled)
            return "This prescription has been cancelled.";
        if (prescription.DateWritten > today)
            return $"Post-dated: written for {AuDate.Format(prescription.DateWritten)}, which is in the future.";

        var expiry = ExpiryDate(prescription.DateWritten, schedule);
        if (today > expiry)
            return $"Script expired on {AuDate.Format(expiry)}.";
        if (prescription.SuppliesRemaining == 0)
            return "No repeats left: every supply has been dispensed.";
        if (prescription.QuantityPerSupply <= 0)
            return "The prescription quantity must be at least 1.";

        return null;
    }
}
