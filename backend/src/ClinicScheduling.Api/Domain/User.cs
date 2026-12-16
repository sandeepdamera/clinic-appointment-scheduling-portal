namespace ClinicScheduling.Api.Domain;

/// <summary>An account that can sign in to the portal. Patients book visits; staff publish slots.</summary>
public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Email { get; set; }
    public required string FullName { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public required string Role { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
