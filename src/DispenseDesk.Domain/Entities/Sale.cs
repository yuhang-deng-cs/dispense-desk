namespace DispenseDesk.Domain.Entities;

public class Sale
{
    public int Id { get; set; }
    public DateTime CompletedAtUtc { get; set; }
    public PaymentMethod PaymentMethod { get; set; }

    /// <summary>Sum of line totals, GST inclusive.</summary>
    public decimal Total { get; set; }
    public decimal GstTotal { get; set; }
    /// <summary>Cash rounding to 5c. Zero for card payments.</summary>
    public decimal RoundingAdjustment { get; set; }
    public decimal AmountDue { get; set; }
    public decimal Tendered { get; set; }
    public decimal Change { get; set; }
    public string? ApprovedByPharmacist { get; set; }

    public List<SaleLine> Lines { get; set; } = [];
}

public class SaleLine
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public int ProductId { get; set; }
    public required string Description { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal LineTotal { get; set; }
    public decimal GstAmount { get; set; }
}

public class AuditEntry
{
    public int Id { get; set; }
    public DateTime AtUtc { get; set; }
    public required string Category { get; set; }
    public required string Message { get; set; }
}
