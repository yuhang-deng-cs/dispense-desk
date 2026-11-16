namespace DispenseDesk.Domain.Pricing;

/// <summary>
/// Australian cash rounding: there are no 1c or 2c coins, so cash totals round to the nearest 5c.
/// Totals ending in 1-2c round down, 3-4c round up, 6-7c round down, 8-9c round up.
/// Card payments are charged to the cent and never rounded.
/// </summary>
public static class CashRounding
{
    public static decimal Round(decimal amount)
    {
        var cents = (long)(Money.RoundCents(amount) * 100m);
        var sign = Math.Sign(cents);
        cents = Math.Abs(cents);

        var remainder = cents % 5;
        cents = remainder <= 2 ? cents - remainder : cents + (5 - remainder);

        return sign * cents / 100m;
    }
}
