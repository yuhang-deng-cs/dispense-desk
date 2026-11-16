namespace DispenseDesk.Domain.Entities;

public class Product : IVersioned
{
    public int Id { get; set; }
    public required string Barcode { get; set; }
    public required string Name { get; set; }
    public ProductCategory Category { get; set; }
    public PoisonSchedule Schedule { get; set; }

    /// <summary>Shelf price, GST inclusive (Australian retail convention).</summary>
    public decimal RetailPrice { get; set; }
    public bool GstFree { get; set; }

    public bool PbsListed { get; set; }
    /// <summary>PBS dispensed price for the maximum quantity. Null for private (non-PBS) items.</summary>
    public decimal? PbsDispensedPrice { get; set; }

    public int ReorderLevel { get; set; }
    public bool IsActive { get; set; } = true;
    public int Version { get; set; }

    public List<StockBatch> Batches { get; set; } = [];

    public bool IsPrescriptionOnly =>
        Schedule is PoisonSchedule.PrescriptionOnly or PoisonSchedule.ControlledDrug;

    public bool RequiresPharmacistApproval => Schedule == PoisonSchedule.PharmacistOnly;

    public string ScheduleCode => Schedule.Code();

    public int UsableQuantity(DateOnly today) =>
        Batches.Where(b => !b.IsExpired(today)).Sum(b => b.Quantity);
}
