using DispenseDesk.Domain.Dispensing;
using DispenseDesk.Domain.Pricing;
using DispenseDesk.Legacy;

namespace DispenseDesk.Tests.Legacy;

/// <summary>
/// Characterization tests for the VB.NET -> C# migration. The same inputs go to the frozen legacy
/// module (DispenseDesk.Legacy) and to the C# port, and the outputs must match, except for the
/// documented, intentional fixes in docs/MIGRATION.md. Any other difference fails the build.
/// </summary>
public class LegacyParityTests
{
    private static readonly decimal[] Discounts = [0m, 5m, 10m, 12.5m, 15m, 20m, 25m, 33m, 50m];

    /// <summary>
    /// The money amount a legacy Double stands for. A plain (decimal) cast is wrong here: the double
    /// nearest 0.05 is 0.05000000000000000277..., and the cast keeps those digits (docs/DEBUGGING.md, case 1).
    /// The legacy UI always displayed 2 decimal places, so the cents value is what the user saw.
    /// </summary>
    private static decimal Cents(double legacyAmount) => Math.Round((decimal)legacyAmount, 2);

    [Fact]
    public void Cash_rounding_matches_legacy_for_every_amount_up_to_500_dollars()
    {
        for (var cents = 0; cents <= 50_000; cents++)
        {
            var amount = cents / 100m;
            var legacy = Cents(LegacyPosCalc.RoundCash((double)amount));
            Assert.True(legacy == CashRounding.Round(amount), $"Differs at {amount}: legacy {legacy}");
        }
    }

    [Fact]
    public void Gst_matches_legacy_for_every_amount_up_to_500_dollars()
    {
        for (var cents = 0; cents <= 50_000; cents++)
        {
            var amount = cents / 100m;
            var legacy = Cents(LegacyPosCalc.CalcGst((double)amount, gstFree: false));
            Assert.True(legacy == PriceCalculator.GstComponent(amount, gstFree: false), $"Differs at {amount}");
        }
        Assert.Equal(0d, LegacyPosCalc.CalcGst(11, gstFree: true));
    }

    /// <summary>
    /// Fix M1: the port rounds a half-cent discount up (away from zero). Legacy used Double and
    /// Math.Round's banker's rounding, so it could round a half cent down. Every other line matches.
    /// </summary>
    [Fact]
    public void Line_totals_match_legacy_except_documented_half_cent_discounts()
    {
        var checkedLines = 0;
        var halfCentFixes = 0;

        for (var priceCents = 1; priceCents <= 5_000; priceCents += 3)
        for (var qty = 1; qty <= 3; qty++)
        foreach (var pct in Discounts)
        {
            var price = priceCents / 100m;
            var port = PriceCalculator.Line(price, qty, pct, gstFree: true);
            var legacyDiscount = Cents(LegacyPosCalc.CalcLineDiscount((double)price, qty, (double)pct));
            var legacyTotal = Cents(LegacyPosCalc.CalcLineTotal((double)price, qty, (double)pct));
            checkedLines++;

            if (legacyDiscount == port.Discount)
            {
                Assert.True(legacyTotal == port.Total, $"Total differs for {qty} x {price} less {pct}%");
                continue;
            }

            // The only allowed difference: the exact discount sits on a half cent and the port rounded it up.
            var exact = price * qty * pct / 100m;
            var isHalfCent = exact * 1000m % 10m == 5m;
            Assert.True(isHalfCent, $"Unexpected discount difference for {qty} x {price} less {pct}%: legacy {legacyDiscount}, port {port.Discount}");
            Assert.Equal(Math.Round(exact, 2, MidpointRounding.AwayFromZero), port.Discount);
            Assert.Equal(0.01m, Math.Abs(port.Discount - legacyDiscount));
            halfCentFixes++;
        }

        Assert.True(checkedLines > 40_000);
        Assert.True(halfCentFixes > 0, "Expected the grid to include half-cent discounts.");
    }

    [Fact]
    public void Half_cent_discount_example_from_the_migration_notes()
    {
        Assert.Equal(0.42, LegacyPosCalc.CalcLineDiscount(4.25, 1, 10)); // legacy: rounded down
        Assert.Equal(0.43m, PriceCalculator.Line(4.25m, 1, 10m, gstFree: true).Discount);
    }

    /// <summary>
    /// Fix M2: legacy used CInt(), which rounds half to even, so 7 tablets at 2/day printed "4 days"
    /// while 5 tablets at 2/day printed "2 days". The port always rounds down to full days.
    /// </summary>
    [Fact]
    public void Days_supply_matches_legacy_whenever_the_fraction_is_below_one_half()
    {
        decimal[] perDay = [0.5m, 1m, 1.5m, 2m, 3m, 4m, 6m];
        for (var qty = 1; qty <= 200; qty++)
        foreach (var dose in perDay)
        {
            var legacy = LegacyPosCalc.DaysSupply(qty, (double)dose);
            var port = DaysSupply.Calculate(qty, dose);
            var fraction = qty / dose - Math.Floor(qty / dose);

            if (fraction < 0.5m)
                Assert.True(legacy == port, $"{qty} @ {dose}/day: legacy {legacy}, port {port}");
            else
                Assert.True(port == legacy || port == legacy - 1, $"{qty} @ {dose}/day: legacy {legacy}, port {port}");
        }

        Assert.Equal(4, LegacyPosCalc.DaysSupply(7, 2));
        Assert.Equal(3, DaysSupply.Calculate(7, 2));
        Assert.Equal(2, LegacyPosCalc.DaysSupply(5, 2)); // same fraction, different answer: banker's rounding
    }

    /// <summary>Fix M3: legacy printed "SMITH, ." for a patient with no first name.</summary>
    [Theory]
    [InlineData("Olivia", "Bennett")]
    [InlineData("liam", "nguyen")]
    [InlineData(" Grace ", " O'Connor ")]
    public void Label_name_matches_legacy_when_first_name_is_present(string first, string last) =>
        Assert.Equal(LegacyPosCalc.FormatLabelName(first, last), LabelFormatter.PatientLabelName(first, last));

    [Fact]
    public void Label_name_without_first_name_is_fixed()
    {
        Assert.Equal("SMITH, .", LegacyPosCalc.FormatLabelName("", "Smith"));
        Assert.Equal("SMITH", LabelFormatter.PatientLabelName("", "Smith"));
    }
}
