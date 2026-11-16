using DispenseDesk.Domain.Entities;

namespace DispenseDesk.Domain.Pricing;

public sealed record CartItem(Product Product, int Quantity, decimal DiscountPercent = 0m);

public sealed record SaleTotals(
    IReadOnlyList<LineAmounts> Lines,
    decimal Total,
    decimal GstTotal,
    decimal RoundingAdjustment,
    decimal AmountDue);

/// <summary>Pure totals calculation shared by the POS screen (live totals) and the checkout service.</summary>
public static class SaleCalculator
{
    public static SaleTotals Calculate(IReadOnlyList<CartItem> items, PaymentMethod paymentMethod)
    {
        var lines = items
            .Select(i => PriceCalculator.Line(i.Product.RetailPrice, i.Quantity, i.DiscountPercent, i.Product.GstFree))
            .ToList();

        var total = lines.Sum(l => l.Total);
        // GST is worked out per line and summed, as the tax invoice lists it per line.
        var gst = lines.Sum(l => l.Gst);
        var due = paymentMethod == PaymentMethod.Cash ? CashRounding.Round(total) : total;

        return new SaleTotals(lines, total, gst, due - total, due);
    }

    public static decimal Change(decimal amountDue, decimal tendered)
    {
        if (tendered < amountDue)
            throw new DomainException(FormattableString.Invariant(
                $"Tendered ${tendered:0.00} is less than the amount due ${amountDue:0.00}."));
        return tendered - amountDue;
    }
}
