using DispenseDesk.Domain.Entities;

namespace DispenseDesk.Domain.Dispensing;

public sealed record BatchAllocation(StockBatch Batch, int Quantity);

/// <summary>
/// First-expiry-first-out stock picking: take from the batch that expires soonest so stock is not
/// left to expire on the shelf, never pick an expired batch, and split across batches if needed.
/// </summary>
public static class BatchAllocator
{
    public static IReadOnlyList<BatchAllocation> Allocate(IEnumerable<StockBatch> batches, int quantity, DateOnly today)
    {
        if (quantity <= 0)
            throw new DomainException("Quantity must be at least 1.");

        var usable = batches
            .Where(b => b.Quantity > 0 && !b.IsExpired(today))
            .OrderBy(b => b.ExpiryDate)
            .ThenBy(b => b.Id)
            .ToList();

        var available = usable.Sum(b => b.Quantity);
        if (available < quantity)
            throw new DomainException($"Not enough in-date stock: need {quantity}, have {available}.");

        var result = new List<BatchAllocation>();
        var outstanding = quantity;
        foreach (var batch in usable)
        {
            var take = Math.Min(batch.Quantity, outstanding);
            result.Add(new BatchAllocation(batch, take));
            outstanding -= take;
            if (outstanding == 0)
                break;
        }

        return result;
    }

    /// <summary>Decrements the batches. Call only with allocations returned by <see cref="Allocate"/>.</summary>
    public static void Apply(IEnumerable<BatchAllocation> allocations)
    {
        foreach (var a in allocations)
            a.Batch.Quantity -= a.Quantity;
    }
}
