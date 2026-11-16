using System.Globalization;

namespace DispenseDesk.Presentation;

public static class Formatting
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Dollars(decimal amount) =>
        amount < 0 ? "-$" + (-amount).ToString("0.00", Inv) : "$" + amount.ToString("0.00", Inv);

    /// <summary>Accepts "20", "20.5", "$20.50" or " 20 ". Returns null when the text is not a valid amount.</summary>
    public static decimal? ParseDollars(string? text)
    {
        var cleaned = (text ?? string.Empty).Trim().TrimStart('$').Trim();
        return decimal.TryParse(cleaned, NumberStyles.Number, Inv, out var value) && value >= 0 ? value : null;
    }

    public static int? ParseWholeNumber(string? text) =>
        int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, Inv, out var value) ? value : null;
}
