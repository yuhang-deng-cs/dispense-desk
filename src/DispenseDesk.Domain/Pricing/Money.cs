namespace DispenseDesk.Domain.Pricing;

public static class Money
{
    /// <summary>
    /// Round to whole cents, half away from zero (0.425 -> 0.43), which is how a customer expects
    /// a price to round. Math.Round's default is banker's rounding (0.425 -> 0.42); the legacy VB code
    /// relied on that default. See docs/MIGRATION.md.
    /// </summary>
    public static decimal RoundCents(decimal amount) =>
        Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
