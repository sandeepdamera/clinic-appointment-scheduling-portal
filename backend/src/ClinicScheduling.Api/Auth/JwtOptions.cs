namespace ClinicScheduling.Api.Auth;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "clinic-scheduling";
    public string Audience { get; set; } = "clinic-portal";

    /// <summary>HMAC-SHA256 signing key. Must be at least 32 characters. Supply via environment/Key Vault in real deployments.</summary>
    public string SigningKey { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 60;
}
