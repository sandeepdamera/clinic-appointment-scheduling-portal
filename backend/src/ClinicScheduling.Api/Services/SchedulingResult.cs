using ClinicScheduling.Api.Contracts;

namespace ClinicScheduling.Api.Services;

public enum SchedulingOutcome
{
    Success,
    NotFound,
    Invalid,
    SlotTaken
}

public sealed record SchedulingResult<T>(
    SchedulingOutcome Outcome,
    T? Value = default,
    string? Error = null,
    IReadOnlyList<SlotDto>? RemainingOpenings = null)
{
    public static SchedulingResult<T> Ok(T value) => new(SchedulingOutcome.Success, value);
    public static SchedulingResult<T> NotFound(string error) => new(SchedulingOutcome.NotFound, Error: error);
    public static SchedulingResult<T> Invalid(string error) => new(SchedulingOutcome.Invalid, Error: error);
    public static SchedulingResult<T> Taken(string error, IReadOnlyList<SlotDto> openings) =>
        new(SchedulingOutcome.SlotTaken, Error: error, RemainingOpenings: openings);
}
