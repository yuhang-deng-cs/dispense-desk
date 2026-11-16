namespace DispenseDesk.Domain.Pricing;

public sealed record LineAmounts(decimal Gross, decimal Discount, decimal Total, decimal Gst);

/// <summary>
/// C# port of the line-pricing routines in the legacy VB module (DispenseDesk.Legacy.LegacyPosCalc).
/// Behaviour matches the original except for the documented fixes in docs/MIGRATION.md,
/// which tests/DispenseDesk.Tests/Legacy/LegacyParityTests.cs pins down.
/// </summary>
public static class PriceCalculator
{
    public static LineAmounts Line(decimal unitPrice, int quantity, decimal discountPercent, bool gstFree)
    {
        if (quantity <= 0)
            throw new DomainException("Quantity must be at least 1.");
        if (unitPrice < 0)
            throw new DomainException("Price cannot be negative.");
        if (discountPercent is < 0 or > 100)
            throw new DomainException("Discount must be between 0% and 100%.");

        var gross = unitPrice * quantity;
        var discount = Money.RoundCents(gross * discountPercent / 100m);
        var total = gross - discount;
        return new LineAmounts(gross, discount, total, GstComponent(total, gstFree));
    }

    /// <summary>GST included in a GST-inclusive amount: one eleventh at a 10% rate.</summary>
    public static decimal GstComponent(decimal gstInclusiveAmount, bool gstFree) =>
        gstFree ? 0m : Money.RoundCents(gstInclusiveAmount / 11m);
}
