namespace DispenseDesk.Domain.Entities;

public class DispenseRecord
{
    public int Id { get; set; }
    public int PrescriptionId { get; set; }
    public Prescription? Prescription { get; set; }
    public DateTime DispensedAtUtc { get; set; }

    /// <summary>1 = original supply, 2 = first repeat, ...</summary>
    public int SupplyNumber { get; set; }
    public int Quantity { get; set; }
    public decimal PatientCharge { get; set; }
    public bool PbsSubsidised { get; set; }
    public required string PharmacistInitials { get; set; }
    public required string LabelText { get; set; }

    public List<DispenseAllocation> Allocations { get; set; } = [];
}

/// <summary>Which batch the dispensed stock came from (needed for recalls).</summary>
public class DispenseAllocation
{
    public int Id { get; set; }
    public int DispenseRecordId { get; set; }
    public int StockBatchId { get; set; }
    public required string BatchNumber { get; set; }
    public DateOnly ExpiryDate { get; set; }
    public int Quantity { get; set; }
}
