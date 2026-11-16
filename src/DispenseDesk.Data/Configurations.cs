using DispenseDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispenseDesk.Data;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.Property(p => p.Barcode).HasMaxLength(32);
        b.Property(p => p.Name).HasMaxLength(200);
        b.HasIndex(p => p.Barcode).IsUnique();
        b.HasIndex(p => p.Name);
        b.Property(p => p.Category).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.Schedule).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.Version).IsConcurrencyToken();
        b.HasMany(p => p.Batches).WithOne(s => s.Product!).HasForeignKey(s => s.ProductId);
    }
}

internal sealed class StockBatchConfiguration : IEntityTypeConfiguration<StockBatch>
{
    public void Configure(EntityTypeBuilder<StockBatch> b)
    {
        b.Property(s => s.BatchNumber).HasMaxLength(40);
        b.HasIndex(s => new { s.ProductId, s.BatchNumber }).IsUnique();
        b.HasIndex(s => s.ExpiryDate);
        b.Property(s => s.Version).IsConcurrencyToken();
        b.ToTable(t => t.HasCheckConstraint("CK_StockBatches_Quantity", "Quantity >= 0"));
    }
}

internal sealed class PatientConfiguration : IEntityTypeConfiguration<Patient>
{
    public void Configure(EntityTypeBuilder<Patient> b)
    {
        b.Property(p => p.FirstName).HasMaxLength(100);
        b.Property(p => p.LastName).HasMaxLength(100);
        b.Property(p => p.MedicareNumber).HasMaxLength(12);
        b.Property(p => p.ConcessionCardNumber).HasMaxLength(20);
        b.HasIndex(p => new { p.LastName, p.FirstName });
        b.HasMany(p => p.Prescriptions).WithOne(r => r.Patient!).HasForeignKey(r => r.PatientId);
    }
}

internal sealed class PrescriberConfiguration : IEntityTypeConfiguration<Prescriber>
{
    public void Configure(EntityTypeBuilder<Prescriber> b)
    {
        b.Property(p => p.Name).HasMaxLength(150);
        b.Property(p => p.PrescriberNumber).HasMaxLength(10);
        b.HasIndex(p => p.PrescriberNumber).IsUnique();
    }
}

internal sealed class PrescriptionConfiguration : IEntityTypeConfiguration<Prescription>
{
    public void Configure(EntityTypeBuilder<Prescription> b)
    {
        b.Property(p => p.Directions).HasMaxLength(500);
        b.Property(p => p.DosesPerDay).HasPrecision(9, 3);
        b.Property(p => p.Version).IsConcurrencyToken();
        b.HasOne(p => p.Prescriber).WithMany().HasForeignKey(p => p.PrescriberId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(p => p.Product).WithMany().HasForeignKey(p => p.ProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(p => p.Dispenses).WithOne(d => d.Prescription!).HasForeignKey(d => d.PrescriptionId);
        b.ToTable(t => t.HasCheckConstraint(
            "CK_Prescriptions_Supplies", "SuppliesDispensed >= 0 AND SuppliesDispensed <= RepeatsAuthorised + 1"));
    }
}

internal sealed class DispenseRecordConfiguration : IEntityTypeConfiguration<DispenseRecord>
{
    public void Configure(EntityTypeBuilder<DispenseRecord> b)
    {
        b.Property(d => d.PharmacistInitials).HasMaxLength(5);
        b.Property(d => d.LabelText).HasMaxLength(2000);
        b.HasIndex(d => d.DispensedAtUtc);
        b.HasMany(d => d.Allocations).WithOne().HasForeignKey(a => a.DispenseRecordId);
    }
}

internal sealed class DispenseAllocationConfiguration : IEntityTypeConfiguration<DispenseAllocation>
{
    public void Configure(EntityTypeBuilder<DispenseAllocation> b)
    {
        b.Property(a => a.BatchNumber).HasMaxLength(40);
        b.HasOne<StockBatch>().WithMany().HasForeignKey(a => a.StockBatchId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> b)
    {
        b.Property(s => s.PaymentMethod).HasConversion<string>().HasMaxLength(10);
        b.Property(s => s.ApprovedByPharmacist).HasMaxLength(5);
        b.HasIndex(s => s.CompletedAtUtc);
        b.HasMany(s => s.Lines).WithOne().HasForeignKey(l => l.SaleId);
    }
}

internal sealed class SaleLineConfiguration : IEntityTypeConfiguration<SaleLine>
{
    public void Configure(EntityTypeBuilder<SaleLine> b)
    {
        b.Property(l => l.Description).HasMaxLength(200);
        b.Property(l => l.DiscountPercent).HasPrecision(5, 2);
        b.HasOne<Product>().WithMany().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> b)
    {
        b.Property(a => a.Category).HasMaxLength(30);
        b.Property(a => a.Message).HasMaxLength(1000);
        b.HasIndex(a => a.AtUtc);
    }
}
