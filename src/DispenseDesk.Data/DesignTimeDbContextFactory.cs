using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DispenseDesk.Data;

/// <summary>
/// Used only by the dotnet-ef tool to generate SQL Server migrations:
///   dotnet ef migrations add &lt;Name&gt; --project src/DispenseDesk.Data
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<DispenseDeskDbContext>
{
    public DispenseDeskDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<DispenseDeskDbContext>();
        DatabaseSetup.Configure(builder, new DatabaseOptions
        {
            Provider = DatabaseProvider.SqlServer,
            ConnectionString = "Server=(localdb)\\MSSQLLocalDB;Database=DispenseDesk;Trusted_Connection=True;TrustServerCertificate=True",
        });
        return new DispenseDeskDbContext(builder.Options);
    }
}
