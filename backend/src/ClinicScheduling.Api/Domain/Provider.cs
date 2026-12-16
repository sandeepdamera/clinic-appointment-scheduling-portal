namespace ClinicScheduling.Api.Domain;

/// <summary>A clinician whose availability patients can search.</summary>
public class Provider
{
    public int Id { get; set; }
    public required string FullName { get; set; }
    public required string Specialty { get; set; }
    public string Location { get; set; } = string.Empty;

    public List<TimeSlot> Slots { get; set; } = new();
}
