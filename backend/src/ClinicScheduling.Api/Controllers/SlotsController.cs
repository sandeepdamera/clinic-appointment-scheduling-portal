using ClinicScheduling.Api.Auth;
using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicScheduling.Api.Controllers;

[ApiController]
[Route("api/slots")]
[Authorize]
public class SlotsController(AvailabilityService availability) : ControllerBase
{
    /// <summary>Search open (unbooked, future) slots by provider, specialty and date range.</summary>
    [HttpGet("available")]
    public Task<IReadOnlyList<SlotDto>> Available(
        [FromQuery] int? providerId, [FromQuery] string? specialty,
        [FromQuery] DateTime? fromUtc, [FromQuery] DateTime? toUtc, CancellationToken ct) =>
        availability.SearchAsync(providerId, specialty, fromUtc, toUtc, ct);

    /// <summary>Publish new time slots for a provider. Clinic staff only.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.StaffOnly)]
    [ProducesResponseType<IReadOnlyList<SlotDto>>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Publish(PublishSlotsRequest request, CancellationToken ct)
    {
        var result = await availability.PublishAsync(User.GetUserId(), request, ct);
        return result.Outcome == SchedulingOutcome.Success
            ? StatusCode(StatusCodes.Status201Created, result.Value)
            : this.ToErrorResult(result);
    }
}
