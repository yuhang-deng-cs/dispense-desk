namespace DispenseDesk.Domain.Entities;

public class Patient
{
    public int Id { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public string? MedicareNumber { get; set; }
    public string? ConcessionCardNumber { get; set; }

    public bool IsConcession => !string.IsNullOrWhiteSpace(ConcessionCardNumber);
    public string FullName => $"{FirstName} {LastName}";

    public List<Prescription> Prescriptions { get; set; } = [];
}

public class Prescriber
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string PrescriberNumber { get; set; }
}
