namespace DispenseDesk.Domain.Entities;

public class StockBatch : IVersioned
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public required string BatchNumber { get; set; }

    /// <summary>Last day the batch may be supplied (inclusive).</summary>
    public DateOnly ExpiryDate { get; set; }
    public int Quantity { get; set; }
    public int Version { get; set; }

    public bool IsExpired(DateOnly today) => ExpiryDate < today;
}
