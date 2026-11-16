using System.Globalization;
using System.Text;
using DispenseDesk.Domain.Entities;

namespace DispenseDesk.Core;

public static class ReceiptFormatter
{
    private const int Width = 40;

    public static string Format(Sale sale, TimeZoneInfo? localZone = null)
    {
        var inv = CultureInfo.InvariantCulture;
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(sale.CompletedAtUtc, DateTimeKind.Utc), localZone ?? TimeZoneInfo.Local);
        string Money(decimal d) => (d < 0 ? "-$" : "$") + Math.Abs(d).ToString("0.00", inv);
        string Row(string left, string right) => left.Length + right.Length >= Width
            ? left + " " + right
            : left + new string(' ', Width - left.Length - right.Length) + right;

        var sb = new StringBuilder();
        sb.AppendLine("TAX INVOICE");
        sb.AppendLine($"Sale #{sale.Id}   {local.ToString("dd/MM/yyyy HH:mm", inv)}");
        sb.AppendLine(new string('-', Width));
        foreach (var line in sale.Lines)
        {
            var name = line.Description.Length > Width ? line.Description[..Width] : line.Description;
            sb.AppendLine(name);
            var detail = $"  {line.Quantity} x {Money(line.UnitPrice)}";
            if (line.DiscountAmount > 0)
                detail += $" less {line.DiscountPercent.ToString("0.##", inv)}%";
            sb.AppendLine(Row(detail + (line.GstAmount > 0 ? " *" : ""), Money(line.LineTotal)));
        }
        sb.AppendLine(new string('-', Width));
        sb.AppendLine(Row("Total", Money(sale.Total)));
        if (sale.RoundingAdjustment != 0)
            sb.AppendLine(Row("Cash rounding", Money(sale.RoundingAdjustment)));
        sb.AppendLine(Row("Amount due", Money(sale.AmountDue)));
        sb.AppendLine(Row(sale.PaymentMethod == PaymentMethod.Cash ? "Cash" : "Card", Money(sale.Tendered)));
        if (sale.Change > 0)
            sb.AppendLine(Row("Change", Money(sale.Change)));
        sb.AppendLine(Row("* Includes GST", Money(sale.GstTotal)));
        if (sale.ApprovedByPharmacist is not null)
            sb.AppendLine($"S3 supply approved by {sale.ApprovedByPharmacist}");
        return sb.ToString();
    }
}
