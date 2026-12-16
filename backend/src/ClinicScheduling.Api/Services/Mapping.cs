using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Domain;

namespace ClinicScheduling.Api.Services;

public static class Mapping
{
    public static ProviderDto ToDto(this Provider p) => new(p.Id, p.FullName, p.Specialty, p.Location);

    public static SlotDto ToDto(this TimeSlot s) =>
        new(s.Id, s.ProviderId, s.Provider?.FullName ?? string.Empty, s.Provider?.Specialty ?? string.Empty, s.StartUtc, s.EndUtc);

    public static AppointmentDto ToDto(this Appointment a) =>
        new(a.Id, a.PatientId, a.Patient?.FullName, a.Status.ToString(), a.Reason, a.BookedAtUtc, a.CancelledAtUtc,
            a.RescheduledToAppointmentId, a.Slot!.ToDto());
}
