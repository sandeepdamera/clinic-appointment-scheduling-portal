using System.Data;
using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Data;
using ClinicScheduling.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicScheduling.Api.Services;

/// <summary>Write side: booking, cancelling and rescheduling appointments.</summary>
public class AppointmentService(
    ClinicDbContext db,
    AvailabilityService availability,
    TimeProvider clock,
    ILogger<AppointmentService> logger)
{
    private const string SlotTakenMessage = "That time was just booked by another patient. Please choose one of the remaining openings.";

    public async Task<SchedulingResult<AppointmentDto>> BookAsync(
        Guid patientId, BookAppointmentRequest request, CancellationToken ct = default)
    {
        var slot = await db.TimeSlots.Include(s => s.Provider).SingleOrDefaultAsync(s => s.Id == request.SlotId, ct);
        if (slot is null) return SchedulingResult<AppointmentDto>.NotFound($"Slot {request.SlotId} was not found.");
        if (slot.StartUtc <= clock.GetUtcNow().UtcDateTime)
            return SchedulingResult<AppointmentDto>.Invalid("This slot has already started.");

        var appointment = new Appointment
        {
            SlotId = slot.Id,
            PatientId = patientId,
            Reason = request.Reason,
            BookedAtUtc = clock.GetUtcNow().UtcDateTime
        };
        db.Appointments.Add(appointment);

        try
        {
            // No "is it free?" pre-check: under concurrency a read-then-write check races.
            // The filtered unique index is the single source of truth.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation(ClinicDbContext.OneActiveReservationPerSlotIndex))
        {
            db.ChangeTracker.Clear();
            logger.LogInformation("Slot {SlotId} already booked; rejected booking for patient {PatientId}", slot.Id, patientId);
            return SchedulingResult<AppointmentDto>.Taken(SlotTakenMessage, await availability.RemainingOpeningsForAsync(slot.Id, ct));
        }

        return SchedulingResult<AppointmentDto>.Ok(await LoadDtoAsync(appointment.Id, ct));
    }

    /// <summary>
    /// Moves a booking to a new slot in one transaction: the new slot is reserved first, then the
    /// original is released. If either step fails, both are rolled back and the patient keeps the
    /// original booking.
    /// </summary>
    public async Task<SchedulingResult<AppointmentDto>> RescheduleAsync(
        Guid patientId, Guid appointmentId, RescheduleRequest request, CancellationToken ct = default)
    {
        var original = await db.Appointments.SingleOrDefaultAsync(a => a.Id == appointmentId && a.PatientId == patientId, ct);
        if (original is null) return SchedulingResult<AppointmentDto>.NotFound("Appointment not found.");
        if (original.Status != AppointmentStatus.Booked)
            return SchedulingResult<AppointmentDto>.Invalid("Only active appointments can be rescheduled.");
        if (original.SlotId == request.NewSlotId)
            return SchedulingResult<AppointmentDto>.Invalid("The new slot is the same as the current one.");

        var newSlot = await db.TimeSlots.SingleOrDefaultAsync(s => s.Id == request.NewSlotId, ct);
        if (newSlot is null) return SchedulingResult<AppointmentDto>.NotFound($"Slot {request.NewSlotId} was not found.");
        var now = clock.GetUtcNow().UtcDateTime;
        if (newSlot.StartUtc <= now) return SchedulingResult<AppointmentDto>.Invalid("The new slot has already started.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            // Step 1: reserve the new slot. The filtered unique index rejects it if someone else holds it.
            var replacement = new Appointment
            {
                SlotId = newSlot.Id,
                PatientId = patientId,
                Reason = original.Reason,
                BookedAtUtc = now
            };
            db.Appointments.Add(replacement);
            await db.SaveChangesAsync(ct);

            // Step 2: release the original appointment (kept as history).
            original.Status = AppointmentStatus.Rescheduled;
            original.CancelledAtUtc = now;
            original.RescheduledToAppointmentId = replacement.Id;
            await db.SaveChangesAsync(ct);

            await tx.CommitAsync(ct);
            return SchedulingResult<AppointmentDto>.Ok(await LoadDtoAsync(replacement.Id, ct));
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation(ClinicDbContext.OneActiveReservationPerSlotIndex))
        {
            await tx.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            return SchedulingResult<AppointmentDto>.Taken(SlotTakenMessage, await availability.RemainingOpeningsForAsync(newSlot.Id, ct));
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            logger.LogError("Reschedule of appointment {AppointmentId} failed; rolled back, original booking kept", appointmentId);
            throw;
        }
    }

    public async Task<SchedulingResult<AppointmentDto>> CancelAsync(
        Guid callerId, bool callerIsStaff, Guid appointmentId, CancellationToken ct = default)
    {
        var appointment = await db.Appointments.SingleOrDefaultAsync(
            a => a.Id == appointmentId && (callerIsStaff || a.PatientId == callerId), ct);
        if (appointment is null) return SchedulingResult<AppointmentDto>.NotFound("Appointment not found.");
        if (appointment.Status != AppointmentStatus.Booked)
            return SchedulingResult<AppointmentDto>.Invalid("Only active appointments can be cancelled.");

        appointment.Status = AppointmentStatus.Cancelled;
        appointment.CancelledAtUtc = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return SchedulingResult<AppointmentDto>.Ok(await LoadDtoAsync(appointment.Id, ct));
    }

    /// <summary>Patients only ever see their own rows; staff can see everyone's.</summary>
    public async Task<IReadOnlyList<AppointmentDto>> ListAsync(
        Guid callerId, bool callerIsStaff, bool includeHistory, CancellationToken ct = default)
    {
        var query = Query();
        if (!callerIsStaff) query = query.Where(a => a.PatientId == callerId);
        if (!includeHistory) query = query.Where(a => a.Status == AppointmentStatus.Booked);

        var rows = await query.OrderBy(a => a.Slot!.StartUtc).Take(500).ToListAsync(ct);
        return rows.Select(a => a.ToDto()).ToList();
    }

    public async Task<AppointmentDto?> GetAsync(Guid callerId, bool callerIsStaff, Guid appointmentId, CancellationToken ct = default)
    {
        var row = await Query().SingleOrDefaultAsync(a => a.Id == appointmentId && (callerIsStaff || a.PatientId == callerId), ct);
        return row?.ToDto();
    }

    private IQueryable<Appointment> Query() =>
        db.Appointments.AsNoTracking().Include(a => a.Patient).Include(a => a.Slot).ThenInclude(s => s!.Provider);

    private async Task<AppointmentDto> LoadDtoAsync(Guid id, CancellationToken ct) =>
        (await Query().SingleAsync(a => a.Id == id, ct)).ToDto();
}
