namespace DispenseDesk.Domain.Entities;

public class Prescription : IVersioned
{
    public int Id { get; set; }
    public int PatientId { get; set; }
    public Patient? Patient { get; set; }
    public int PrescriberId { get; set; }
    public Prescriber? Prescriber { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public required string Directions { get; set; }
    /// <summary>Used to work out how many days a supply lasts (printed on the label).</summary>
    public decimal DosesPerDay { get; set; }
    public int QuantityPerSupply { get; set; }
    public int RepeatsAuthorised { get; set; }
    public int SuppliesDispensed { get; set; }
    public DateOnly DateWritten { get; set; }
    public bool IsCancelled { get; set; }
    public int Version { get; set; }

    public List<DispenseRecord> Dispenses { get; set; } = [];

    /// <summary>The original supply plus each repeat.</summary>
    public int TotalSuppliesAuthorised => 1 + RepeatsAuthorised;
    public int SuppliesRemaining => Math.Max(0, TotalSuppliesAuthorised - SuppliesDispensed);
}
