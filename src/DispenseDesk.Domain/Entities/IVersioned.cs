namespace DispenseDesk.Domain.Entities;

/// <summary>
/// Optimistic concurrency token. The DbContext bumps <see cref="Version"/> on every update and
/// EF adds it to the UPDATE's WHERE clause, so two terminals editing the same row cannot both win.
/// An int token (rather than SQL Server rowversion) keeps SQLite and SQL Server behaving the same.
/// </summary>
public interface IVersioned
{
    int Version { get; set; }
}
