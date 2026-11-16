using System.Globalization;
using System.Text;
using DispenseDesk.Domain.Entities;

namespace DispenseDesk.Domain.Dispensing;

public static class LabelFormatter
{
    /// <summary>
    /// "SMITH, J." as printed on dispensing labels. Port of legacy FormatLabelName, which printed
    /// "SMITH, ." when the first name was blank.
    /// </summary>
    public static string PatientLabelName(string? firstName, string? lastName)
    {
        var last = (lastName ?? string.Empty).Trim().ToUpperInvariant();
        var first = (firstName ?? string.Empty).Trim();
        if (first.Length == 0)
            return last;
        return $"{last}, {char.ToUpperInvariant(first[0])}.";
    }

    public static string Format(
        Prescription prescription,
        Patient patient,
        Prescriber prescriber,
        Product product,
        int supplyNumber,
        DateOnly dispensedOn,
        string pharmacistInitials)
    {
        var inv = CultureInfo.InvariantCulture;
        var repeatsLeft = prescription.TotalSuppliesAuthorised - supplyNumber;
        var days = DaysSupply.Calculate(prescription.QuantityPerSupply, prescription.DosesPerDay);

        var sb = new StringBuilder();
        sb.AppendLine($"{PatientLabelName(patient.FirstName, patient.LastName),-28}{dispensedOn.ToString("dd/MM/yyyy", inv)}");
        sb.AppendLine($"{product.Name}  x{prescription.QuantityPerSupply}");
        sb.AppendLine(prescription.Directions);
        sb.Append($"Supply {supplyNumber} of {prescription.TotalSuppliesAuthorised} ");
        sb.Append(repeatsLeft switch
        {
            0 => "(no repeats)",
            1 => "(1 repeat left)",
            _ => $"({repeatsLeft} repeats left)",
        });
        if (days > 0)
            sb.Append($"   approx. {days} day{(days == 1 ? "" : "s")}");
        sb.AppendLine();
        sb.AppendLine($"{prescriber.Name}   Rx {prescription.Id}   {pharmacistInitials.ToUpperInvariant()}");
        sb.Append("KEEP OUT OF REACH OF CHILDREN");
        return sb.ToString();
    }
}
