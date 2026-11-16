using DispenseDesk.Domain;
using DispenseDesk.Domain.Entities;
using DispenseDesk.Domain.Pricing;

namespace DispenseDesk.Tests.Domain;

public class CashRoundingTests
{
    [Theory]
    [InlineData("10.00", "10.00")]
    [InlineData("10.01", "10.00")]
    [InlineData("10.02", "10.00")]
    [InlineData("10.03", "10.05")]
    [InlineData("10.04", "10.05")]
    [InlineData("10.05", "10.05")]
    [InlineData("10.06", "10.05")]
    [InlineData("10.07", "10.05")]
    [InlineData("10.08", "10.10")]
    [InlineData("10.09", "10.10")]
    [InlineData("0.02", "0.00")]
    [InlineData("-10.03", "-10.05")] // refunds round symmetrically
    public void Rounds_to_nearest_five_cents(string amount, string expected) =>
        Assert.Equal(decimal.Parse(expected), CashRounding.Round(decimal.Parse(amount)));
}

public class PriceCalculatorTests
{
    [Fact]
    public void Line_without_discount_is_price_times_quantity()
    {
        var line = PriceCalculator.Line(4.25m, 3, 0m, gstFree: false);

        Assert.Equal(12.75m, line.Total);
        Assert.Equal(0m, line.Discount);
        Assert.Equal(1.16m, line.Gst); // 12.75 / 11 = 1.159
    }

    [Fact]
    public void Discount_at_a_half_cent_rounds_up_not_to_even()
    {
        // $4.25 less 10% = 0.425 discount. Banker's rounding would give 0.42; customers expect 0.43.
        var line = PriceCalculator.Line(4.25m, 1, 10m, gstFree: false);

        Assert.Equal(0.43m, line.Discount);
        Assert.Equal(3.82m, line.Total);
    }

    [Fact]
    public void Gst_free_line_has_no_gst() =>
        Assert.Equal(0m, PriceCalculator.Line(14.99m, 2, 0m, gstFree: true).Gst);

    [Fact]
    public void Gst_is_one_eleventh_of_inclusive_price() =>
        Assert.Equal(1.00m, PriceCalculator.GstComponent(11.00m, gstFree: false));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(1, -5)]
    [InlineData(1, 101)]
    public void Rejects_invalid_quantity_or_discount(int qty, decimal discount) =>
        Assert.Throws<DomainException>(() => PriceCalculator.Line(5m, qty, discount, gstFree: false));
}

public class SaleCalculatorTests
{
    private static Product Item(decimal price, bool gstFree) =>
        new() { Barcode = "1", Name = "Item", RetailPrice = price, GstFree = gstFree };

    [Fact]
    public void Cash_sale_rounds_total_and_records_adjustment()
    {
        CartItem[] cart = [new(Item(4.25m, gstFree: false), 1), new(Item(6.99m, gstFree: true), 1)];

        var totals = SaleCalculator.Calculate(cart, PaymentMethod.Cash);

        Assert.Equal(11.24m, totals.Total);
        Assert.Equal(11.25m, totals.AmountDue);
        Assert.Equal(0.01m, totals.RoundingAdjustment);
        Assert.Equal(0.39m, totals.GstTotal); // only the $4.25 item carries GST
    }

    [Fact]
    public void Card_sale_is_charged_to_the_cent()
    {
        CartItem[] cart = [new(Item(4.25m, gstFree: false), 1), new(Item(6.99m, gstFree: true), 1)];

        var totals = SaleCalculator.Calculate(cart, PaymentMethod.Card);

        Assert.Equal(11.24m, totals.AmountDue);
        Assert.Equal(0m, totals.RoundingAdjustment);
    }

    [Fact]
    public void Change_is_tendered_minus_due() =>
        Assert.Equal(8.75m, SaleCalculator.Change(11.25m, 20m));

    [Fact]
    public void Tendering_less_than_due_is_rejected()
    {
        var ex = Assert.Throws<DomainException>(() => SaleCalculator.Change(11.25m, 10m));
        Assert.Contains("$10.00", ex.Message);
    }
}
