using System.Globalization;
using DispenseDesk.Data;
using DispenseDesk.Domain;
using DispenseDesk.Domain.Dispensing;
using DispenseDesk.Domain.Entities;
using DispenseDesk.Domain.Pricing;
using Microsoft.EntityFrameworkCore;

namespace DispenseDesk.Core;

public sealed record CheckoutLine(int ProductId, int Quantity, decimal DiscountPercent = 0m);

public sealed record CheckoutRequest(
    IReadOnlyList<CheckoutLine> Lines,
    PaymentMethod PaymentMethod,
    decimal Tendered,
    string? PharmacistInitials = null);

public class SaleService(IDbContextFactory<DispenseDeskDbContext> dbFactory, TimeProvider clock)
{
    public const string ConcurrencyMessage =
        "Stock for an item in this sale was changed at another terminal. Nothing was charged - please try again.";

    public async Task<Sale> CheckoutAsync(CheckoutRequest request, CancellationToken ct = default)
    {
        if (request.Lines.Count == 0)
            throw new DomainException("The cart is empty.");

        var today = clock.LocalToday();
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var ids = request.Lines.Select(l => l.ProductId).Distinct().ToList();
        var products = await db.Products
            .Include(p => p.Batches)
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        var items = new List<CartItem>();
        foreach (var line in request.Lines)
        {
            if (!products.TryGetValue(line.ProductId, out var product) || !product.IsActive)
                throw new DomainException($"Product {line.ProductId} is not available for sale.");
            if (product.IsPrescriptionOnly)
                throw new DomainException($"{product.Name} is prescription only. Use the Dispense screen.");
            items.Add(new CartItem(product, line.Quantity, line.DiscountPercent));
        }

        var initials = request.PharmacistInitials?.Trim().ToUpperInvariant();
        var needsPharmacist = items.Any(i => i.Product.RequiresPharmacistApproval);
        if (needsPharmacist && string.IsNullOrEmpty(initials))
            throw new DomainException("This sale includes a Pharmacist Only (S3) medicine. A pharmacist must approve it.");

        var totals = SaleCalculator.Calculate(items, request.PaymentMethod);
        var tendered = request.PaymentMethod == PaymentMethod.Card ? totals.AmountDue : request.Tendered;
        var change = SaleCalculator.Change(totals.AmountDue, tendered);

        // Take stock FEFO. Each Apply updates the tracked batches, so two lines for the same
        // product draw down the same batches correctly.
        foreach (var item in items)
        {
            try
            {
                BatchAllocator.Apply(BatchAllocator.Allocate(item.Product.Batches, item.Quantity, today));
            }
            catch (DomainException ex)
            {
                throw new DomainException($"{item.Product.Name}: {ex.Message}");
            }
        }

        var sale = new Sale
        {
            CompletedAtUtc = clock.GetUtcNow().UtcDateTime,
            PaymentMethod = request.PaymentMethod,
            Total = totals.Total,
            GstTotal = totals.GstTotal,
            RoundingAdjustment = totals.RoundingAdjustment,
            AmountDue = totals.AmountDue,
            Tendered = tendered,
            Change = change,
            ApprovedByPharmacist = needsPharmacist ? initials : null,
            Lines = items.Zip(totals.Lines, (item, amounts) => new SaleLine
            {
                ProductId = item.Product.Id,
                Description = item.Product.Name,
                Quantity = item.Quantity,
                UnitPrice = item.Product.RetailPrice,
                DiscountPercent = item.DiscountPercent,
                DiscountAmount = amounts.Discount,
                LineTotal = amounts.Total,
                GstAmount = amounts.Gst,
            }).ToList(),
        };
        db.Sales.Add(sale);
        db.Audit(clock, "Sale", string.Create(CultureInfo.InvariantCulture,
            $"{request.PaymentMethod} sale of {items.Sum(i => i.Quantity)} item(s), ${totals.AmountDue:0.00}."));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new DomainException(ConcurrencyMessage);
        }

        return sale;
    }
}
