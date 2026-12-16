using ClinicScheduling.Api.Auth;
using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Domain;
using ClinicScheduling.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicScheduling.Api.Controllers;

[ApiController]
[Route("api/appointments")]
[Authorize]
public class AppointmentsController(AppointmentService appointments) : ControllerBase
{
    private bool IsStaff => User.IsInRole(Roles.Staff);

    /// <summary>Patients get only their own appointments (from the JWT subject); staff get all.</summary>
    [HttpGet]
    public Task<IReadOnlyList<AppointmentDto>> List([FromQuery] bool includeHistory, CancellationToken ct) =>
        appointments.ListAsync(User.GetUserId(), IsStaff, includeHistory, ct);

    [HttpGet("{id:guid}", Name = nameof(GetAppointment))]
    public async Task<ActionResult<AppointmentDto>> GetAppointment(Guid id, CancellationToken ct)
    {
        // Another patient's appointment returns 404 rather than 403 so ids can't be probed.
        var dto = await appointments.GetAsync(User.GetUserId(), IsStaff, id, ct);
        return dto is null ? NotFound() : dto;
    }

    /// <summary>Book a slot for the calling patient. 409 + remaining openings if the slot was taken first.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.PatientOnly)]
    [ProducesResponseType<AppointmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<SlotConflictResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Book(BookAppointmentRequest request, CancellationToken ct)
    {
        var result = await appointments.BookAsync(User.GetUserId(), request, ct);
        return result.Outcome == SchedulingOutcome.Success
            ? CreatedAtRoute(nameof(GetAppointment), new { id = result.Value!.Id }, result.Value)
            : this.ToErrorResult(result, request.SlotId);
    }

    /// <summary>Move an appointment to another slot atomically (reserve new, then release old).</summary>
    [HttpPost("{id:guid}/reschedule")]
    [Authorize(Policy = Policies.PatientOnly)]
    [ProducesResponseType<AppointmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<SlotConflictResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reschedule(Guid id, RescheduleRequest request, CancellationToken ct)
    {
        var result = await appointments.RescheduleAsync(User.GetUserId(), id, request, ct);
        return result.Outcome == SchedulingOutcome.Success ? Ok(result.Value) : this.ToErrorResult(result, request.NewSlotId);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var result = await appointments.CancelAsync(User.GetUserId(), IsStaff, id, ct);
        return result.Outcome == SchedulingOutcome.Success ? Ok(result.Value) : this.ToErrorResult(result);
    }
}
