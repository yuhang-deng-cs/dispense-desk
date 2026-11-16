using System.Globalization;

namespace DispenseDesk.Domain;

public static class AuDate
{
    /// <summary>
    /// dd/MM/yyyy whatever the machine's culture. In a .NET format string "/" means "the culture's date
    /// separator", so "{d:dd/MM/yyyy}" printed 06-12-2026 on a PC set to a Chinese locale.
    /// </summary>
    public static string Format(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
