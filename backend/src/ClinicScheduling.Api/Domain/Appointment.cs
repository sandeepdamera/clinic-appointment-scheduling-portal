namespace ClinicScheduling.Api.Domain;

/// <summary>
/// A patient's reservation of a time slot. Cancelled and rescheduled rows are kept for history;
/// the filtered unique index on (SlotId) WHERE Status = 'Booked' guarantees at most one active
/// reservation per slot.
/// </summary>
public class Appointment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int SlotId { get; set; }
    public TimeSlot? Slot { get; set; }
    public Guid PatientId { get; set; }
    public User? Patient { get; set; }
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Booked;
    public string? Reason { get; set; }
    public DateTime BookedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAtUtc { get; set; }

    /// <summary>Set on the original appointment when it was released by a reschedule.</summary>
    public Guid? RescheduledToAppointmentId { get; set; }
}

public enum AppointmentStatus
{
    Booked,
    Cancelled,
    Rescheduled
}
