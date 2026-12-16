namespace ClinicScheduling.Api.Domain;

/// <summary>
/// A bookable window on a provider's calendar, published by clinic staff.
/// A slot is "open" when it has no appointment in the Booked state.
/// </summary>
public class TimeSlot
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    public Provider? Provider { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public Guid PublishedByUserId { get; set; }
    public DateTime PublishedAtUtc { get; set; } = DateTime.UtcNow;

    public List<Appointment> Appointments { get; set; } = new();
}
