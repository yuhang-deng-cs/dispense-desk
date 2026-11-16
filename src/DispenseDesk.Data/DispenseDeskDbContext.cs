using DispenseDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DispenseDesk.Data;

public class DispenseDeskDbContext(DbContextOptions<DispenseDeskDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockBatch> StockBatches => Set<StockBatch>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Prescriber> Prescribers => Set<Prescriber>();
    public DbSet<Prescription> Prescriptions => Set<Prescription>();
    public DbSet<DispenseRecord> DispenseRecords => Set<DispenseRecord>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Money everywhere: decimal(18,2) in SQL Server instead of EF's warning-producing default.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DispenseDeskDbContext).Assembly);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        BumpVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        BumpVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Every UPDATE of a versioned row becomes "... WHERE Id = @id AND Version = @originalVersion".
    /// If another terminal saved first, zero rows match and EF throws DbUpdateConcurrencyException.
    /// </summary>
    private void BumpVersions()
    {
        foreach (var entry in ChangeTracker.Entries<IVersioned>())
        {
            if (entry.State == EntityState.Modified)
                entry.Entity.Version++;
        }
    }
}
