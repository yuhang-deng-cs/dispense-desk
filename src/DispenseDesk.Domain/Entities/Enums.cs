namespace DispenseDesk.Domain.Entities;

public enum ProductCategory
{
    Medicine,
    OverTheCounter,
    Retail,
}

/// <summary>Poisons Standard schedule. Drives what the POS may sell and how long a script stays valid.</summary>
public enum PoisonSchedule
{
    Unscheduled = 0,
    PharmacyMedicine = 2,      // S2
    PharmacistOnly = 3,        // S3: needs a pharmacist to approve the sale
    PrescriptionOnly = 4,      // S4: dispense only, never over the counter
    ControlledDrug = 8,        // S8: dispense only, shorter script validity
}

public static class PoisonScheduleExtensions
{
    /// <summary>Short code used on screens and labels: S2, S3, S4, S8, or "-" for unscheduled.</summary>
    public static string Code(this PoisonSchedule schedule) =>
        schedule == PoisonSchedule.Unscheduled ? "-" : $"S{(int)schedule}";
}

public enum PaymentMethod
{
    Cash,
    Card,
}
