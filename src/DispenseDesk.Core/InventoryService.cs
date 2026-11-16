using System.Globalization;
using DispenseDesk.Data;
using DispenseDesk.Domain;
using DispenseDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DispenseDesk.Core;

public sealed record StockRow(
    int ProductId,
    string Barcode,
    string Name,
    PoisonSchedule Schedule,
    int UsableQuantity,
    int ExpiredQuantity,
    int ReorderLevel,
    DateOnly? NextExpiry)
{
    public bool NeedsReorder => UsableQuantity < ReorderLevel;
    public string ScheduleCode => Schedule.Code();
}

public sealed record BatchRow(string ProductName, string BatchNumber, DateOnly ExpiryDate, int Quantity, int DaysLeft)
{
    public bool IsExpired => DaysLeft < 0;
}

public class InventoryService(IDbContextFactory<DispenseDeskDbContext> dbFactory, TimeProvider clock)
{
    public async Task<IReadOnlyList<StockRow>> GetStockAsync(CancellationToken ct = default)
    {
        var today = clock.LocalToday();
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var products = await db.Products.AsNoTracking()
            .Include(p => p.Batches)
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);

        return products.Select(p => new StockRow(
            p.Id,
            p.Barcode,
            p.Name,
            p.Schedule,
            p.UsableQuantity(today),
            p.Batches.Where(b => b.IsExpired(today)).Sum(b => b.Quantity),
            p.ReorderLevel,
            p.Batches.Where(b => b.Quantity > 0 && !b.IsExpired(today)).Select(b => (DateOnly?)b.ExpiryDate).Min()))
            .ToList();
    }

    /// <summary>Batches still holding stock that have expired or expire within <paramref name="withinDays"/>.</summary>
    public async Task<IReadOnlyList<BatchRow>> GetExpiringBatchesAsync(int withinDays, CancellationToken ct = default)
    {
        var today = clock.LocalToday();
        var horizon = today.AddDays(withinDays);
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var batches = await db.StockBatches.AsNoTracking()
            .Include(b => b.Product)
            .Where(b => b.Quantity > 0 && b.ExpiryDate <= horizon)
            .OrderBy(b => b.ExpiryDate)
            .ToListAsync(ct);

        return batches.Select(b => new BatchRow(
            b.Product!.Name,
            b.BatchNumber,
            b.ExpiryDate,
            b.Quantity,
            b.ExpiryDate.DayNumber - today.DayNumber)).ToList();
    }

    public async Task ReceiveStockAsync(int productId, string batchNumber, DateOnly expiryDate, int quantity, CancellationToken ct = default)
    {
        batchNumber = batchNumber?.Trim().ToUpperInvariant() ?? string.Empty;
        if (batchNumber.Length == 0)
            throw new DomainException("Enter a batch number.");
        if (quantity <= 0)
            throw new DomainException("Quantity received must be at least 1.");
        if (expiryDate <= clock.LocalToday())
            throw new DomainException("Cannot receive stock that is already expired.");

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var product = await db.Products.Include(p => p.Batches).SingleOrDefaultAsync(p => p.Id == productId, ct)
            ?? throw new DomainException($"Product {productId} was not found.");

        var batch = product.Batches.SingleOrDefault(b => b.BatchNumber == batchNumber);
        if (batch is null)
        {
            product.Batches.Add(new StockBatch { BatchNumber = batchNumber, ExpiryDate = expiryDate, Quantity = quantity });
        }
        else if (batch.ExpiryDate != expiryDate)
        {
            throw new DomainException(
                $"Batch {batchNumber} is already recorded with expiry {AuDate.Format(batch.ExpiryDate)}. Check the carton.");
        }
        else
        {
            batch.Quantity += quantity;
        }

        db.Audit(clock, "Stock", string.Create(CultureInfo.InvariantCulture,
            $"Received {quantity} x {product.Name}, batch {batchNumber}, expiry {expiryDate:dd/MM/yyyy}."));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Zeroes every expired batch (stock goes to returns/destruction). Returns units written off.</summary>
    public async Task<int> WriteOffExpiredAsync(CancellationToken ct = default)
    {
        var today = clock.LocalToday();
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var expired = await db.StockBatches.Include(b => b.Product)
            .Where(b => b.Quantity > 0 && b.ExpiryDate < today)
            .ToListAsync(ct);

        var units = 0;
        foreach (var batch in expired)
        {
            units += batch.Quantity;
            db.Audit(clock, "Stock", $"Wrote off {batch.Quantity} x {batch.Product!.Name}, batch {batch.BatchNumber} (expired).");
            batch.Quantity = 0;
        }

        await db.SaveChangesAsync(ct);
        return units;
    }
}
