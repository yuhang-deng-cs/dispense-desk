namespace DispenseDesk.Domain.Dispensing;

public static class DaysSupply
{
    /// <summary>
    /// Whole days a supply covers. Rounds DOWN: 7 tablets at 2 a day lasts 3 full days, not 4.
    /// The legacy VB code used CInt(), which rounds half-to-even and gave 4 days here (and 2 days for
    /// 5 tablets at 2 a day, so it was not even consistent). See docs/MIGRATION.md.
    /// </summary>
    public static int Calculate(int quantity, decimal dosesPerDay)
    {
        if (quantity <= 0 || dosesPerDay <= 0)
            return 0;
        return (int)Math.Floor(quantity / dosesPerDay);
    }
}
