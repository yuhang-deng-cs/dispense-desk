using DispenseDesk.Domain.Entities;

namespace DispenseDesk.Domain.Dispensing;

/// <summary>
/// PBS patient co-payment caps. Values come from configuration (appsettings.json) because the
/// government changes them; the defaults are the 2026 general and concession amounts.
/// </summary>
public sealed record PbsSettings
{
    public decimal GeneralCopayment { get; init; } = 25.00m;
    public decimal ConcessionCopayment { get; init; } = 7.70m;
}

public sealed record PatientCharge(decimal Amount, bool PbsSubsidised);

public static class PbsPricing
{
    /// <summary>
    /// A PBS-listed medicine costs the patient the dispensed price or the co-payment, whichever is lower.
    /// Anything else is a private script at the full retail price.
    /// </summary>
    public static PatientCharge ChargeFor(Product product, Patient patient, PbsSettings settings)
    {
        if (!product.PbsListed || product.PbsDispensedPrice is not { } dispensedPrice)
            return new PatientCharge(product.RetailPrice, PbsSubsidised: false);

        var cap = patient.IsConcession ? settings.ConcessionCopayment : settings.GeneralCopayment;
        return new PatientCharge(Math.Min(dispensedPrice, cap), PbsSubsidised: dispensedPrice > cap);
    }
}
