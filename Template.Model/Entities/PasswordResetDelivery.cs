namespace Template.Model.Entities;

/// <summary>Durable recovery request. The recipient is protected with ASP.NET Data Protection.</summary>
public sealed class PasswordResetDelivery
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ProtectedEmail { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
    public int Attempts { get; set; }
}
