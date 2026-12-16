using System.ComponentModel.DataAnnotations;

namespace ClinicScheduling.Api.Contracts;

public record ProviderDto(int Id, string FullName, string Specialty, string Location);

public record SlotDto(int Id, int ProviderId, string ProviderName, string Specialty, DateTime StartUtc, DateTime EndUtc);

public record PublishSlotsRequest(
    [Range(1, int.MaxValue)] int ProviderId,
    [Required, MinLength(1), MaxLength(100)] List<SlotWindow> Slots);

public record SlotWindow(DateTime StartUtc, DateTime EndUtc);

public record BookAppointmentRequest(
    [Range(1, int.MaxValue)] int SlotId,
    [MaxLength(500)] string? Reason);

public record RescheduleRequest([Range(1, int.MaxValue)] int NewSlotId);

public record AppointmentDto(
    Guid Id,
    Guid PatientId,
    string? PatientName,
    string Status,
    string? Reason,
    DateTime BookedAtUtc,
    DateTime? CancelledAtUtc,
    Guid? RescheduledToAppointmentId,
    SlotDto Slot);

/// <summary>Body of an HTTP 409 when the requested slot was taken by someone else first.</summary>
public record SlotConflictResponse(string Message, int SlotId, IReadOnlyList<SlotDto> RemainingOpenings);
