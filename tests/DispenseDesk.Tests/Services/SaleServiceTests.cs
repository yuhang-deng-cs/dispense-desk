using DispenseDesk.Core;
using DispenseDesk.Domain;
using DispenseDesk.Domain.Entities;
using DispenseDesk.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace DispenseDesk.Tests.Services;

public class SaleServiceTests
{
    [Fact]
    public async Task Cash_sale_is_saved_with_rounding_change_gst_and_audit()
    {
        using var db = new TestDatabase();
        var service = new SaleService(db.Factory, db.Clock);
        var paracetamol = db.Product("Paracetamol");
        var ibuprofen = db.Product("Ibuprofen");

        var sale = await service.CheckoutAsync(new CheckoutRequest(
            [new(paracetamol.Id, 1), new(ibuprofen.Id, 1)], PaymentMethod.Cash, Tendered: 20m));

        Assert.Equal(11.24m, sale.Total);
        Assert.Equal(11.25m, sale.AmountDue);
        Assert.Equal(8.75m, sale.Change);
        Assert.Equal(0.39m, sale.GstTotal);

        await using var ctx = db.CreateContext();
        var saved = await ctx.Sales.Include(s => s.Lines).SingleAsync();
        Assert.Equal(2, saved.Lines.Count);
        Assert.Equal(47, db.Product("Paracetamol").UsableQuantity(db.Clock.LocalToday()));
        Assert.Contains(await ctx.AuditEntries.ToListAsync(), a => a.Category == "Sale");
    }

    [Fact]
    public async Task Card_sale_charges_exact_amount_and_ignores_tendered()
    {
        using var db = new TestDatabase();
        var service = new SaleService(db.Factory, db.Clock);

        var sale = await service.CheckoutAsync(new CheckoutRequest(
            [new(db.Product("Paracetamol").Id, 1), new(db.Product("Ibuprofen").Id, 1)], PaymentMethod.Card, Tendered: 0m));

        Assert.Equal(11.24m, sale.AmountDue);
        Assert.Equal(0m, sale.Change);
        Assert.Equal(0m, sale.RoundingAdjustment);
    }

    [Fact]
    public async Task Prescription_only_medicine_cannot_be_sold_over_the_counter()
    {
        using var db = new TestDatabase();
        var service = new SaleService(db.Factory, db.Clock);

        var ex = await Assert.ThrowsAsync<DomainException>(() => service.CheckoutAsync(new CheckoutRequest(
            [new(db.Product("Amoxicillin").Id, 1)], PaymentMethod.Card, 0m)));

        Assert.Contains("prescription only", ex.Message);
    }

    [Fact]
    public async Task Pharmacist_only_medicine_needs_pharmacist_initials()
    {
        using var db = new TestDatabase();
        var service = new SaleService(db.Factory, db.Clock);
        var salbutamol = db.Product("Salbutamol").Id;

        await Assert.ThrowsAsync<DomainException>(() => service.CheckoutAsync(new CheckoutRequest(
            [new(salbutamol, 1)], PaymentMethod.Card, 0m)));

        var sale = await service.CheckoutAsync(new CheckoutRequest([new(salbutamol, 1)], PaymentMethod.Card, 0m, " jd "));
        Assert.Equal("JD", sale.ApprovedByPharmacist);
    }

    [Fact]
    public async Task Two_lines_for_the_same_product_cannot_oversell()
    {
        using var db = new TestDatabase();
        var service = new SaleService(db.Factory, db.Clock);
        var handCream = db.Product("Hand cream").Id; // 4 in stock

        var ex = await Assert.ThrowsAsync<DomainException>(() => service.CheckoutAsync(new CheckoutRequest(
            [new(handCream, 3), new(handCream, 2)], PaymentMethod.Card, 0m)));

        Assert.Contains("need 2, have 1", ex.Message);
        Assert.Equal(4, db.Product("Hand cream").Batches.Single().Quantity); // nothing saved
    }

    [Fact]
    public async Task Stock_changed_by_another_terminal_rolls_back_the_whole_sale()
    {
        var otherTerminal = new SimulateOtherTerminal();
        using var db = new TestDatabase(interceptors: otherTerminal);
        var service = new SaleService(db.Factory, db.Clock);
        var product = db.Product("Paracetamol");

        // Another till sells the same stock between our read and our save.
        otherTerminal.Arm($"UPDATE StockBatches SET Quantity = Quantity - 1, Version = Version + 1 WHERE ProductId = {product.Id}");

        var ex = await Assert.ThrowsAsync<DomainException>(() => service.CheckoutAsync(new CheckoutRequest(
            [new(product.Id, 2)], PaymentMethod.Card, 0m)));

        Assert.Equal(SaleService.ConcurrencyMessage, ex.Message);
        await using var ctx = db.CreateContext();
        Assert.Empty(await ctx.Sales.ToListAsync());
        Assert.Equal(47, db.Product("Paracetamol").Batches.Single().Quantity); // only the other till's sale
    }
}
