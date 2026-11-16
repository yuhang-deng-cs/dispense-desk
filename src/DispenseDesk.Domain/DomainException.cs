namespace DispenseDesk.Domain;

/// <summary>A business rule was broken. The message is safe to show to the user.</summary>
public class DomainException(string message) : Exception(message);
