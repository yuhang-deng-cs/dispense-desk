namespace DispenseDesk.Tests.Support;

/// <summary>
/// Runs only when DISPENSEDESK_SQLSERVER holds a SQL Server connection string (CI provides one via a
/// SQL Server container; locally you can point it at LocalDB). Otherwise the test is reported as skipped.
/// </summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public const string EnvironmentVariable = "DISPENSEDESK_SQLSERVER";

    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(EnvironmentVariable)))
            Skip = $"Set {EnvironmentVariable} to a SQL Server connection string to run this test.";
    }
}
