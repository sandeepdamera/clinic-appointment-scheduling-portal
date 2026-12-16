using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClinicScheduling.Api.Controllers;

internal static class ResultExtensions
{
    /// <summary>Maps a non-success scheduling result to the matching HTTP response.</summary>
    public static IActionResult ToErrorResult<T>(this ControllerBase controller, SchedulingResult<T> result, int slotId = 0) =>
        result.Outcome switch
        {
            SchedulingOutcome.NotFound => controller.Problem(result.Error, statusCode: StatusCodes.Status404NotFound),
            SchedulingOutcome.Invalid => controller.Problem(result.Error, statusCode: StatusCodes.Status400BadRequest),
            SchedulingOutcome.SlotTaken => controller.Conflict(
                new SlotConflictResponse(result.Error!, slotId, result.RemainingOpenings ?? [])),
            _ => throw new InvalidOperationException($"Unexpected outcome {result.Outcome}")
        };
}
