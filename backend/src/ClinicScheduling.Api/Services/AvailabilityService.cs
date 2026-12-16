using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Data;
using ClinicScheduling.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicScheduling.Api.Services;

/// <summary>Read side: which slots are open, and publishing new ones.</summary>
public class AvailabilityService(ClinicDbContext db, TimeProvider clock)
{
    public const int MaxResults = 200;

    private IQueryable<TimeSlot> OpenSlots()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return db.TimeSlots
            .AsNoTracking()
            .Include(s => s.Provider)
            .Where(s => s.StartUtc > now)
            .Where(s => !s.Appointments.Any(a => a.Status == AppointmentStatus.Booked));
    }

    public async Task<IReadOnlyList<SlotDto>> SearchAsync(
        int? providerId, string? specialty, DateTime? fromUtc, DateTime? toUtc, CancellationToken ct = default)
    {
        var query = OpenSlots();
        if (providerId is not null) query = query.Where(s => s.ProviderId == providerId);
        if (!string.IsNullOrWhiteSpace(specialty)) query = query.Where(s => s.Provider!.Specialty == specialty);
        if (fromUtc is not null) query = query.Where(s => s.StartUtc >= fromUtc);
        if (toUtc is not null) query = query.Where(s => s.StartUtc < toUtc);

        var slots = await query.OrderBy(s => s.StartUtc).ThenBy(s => s.ProviderId).Take(MaxResults).ToListAsync(ct);
        return slots.Select(s => s.ToDto()).ToList();
    }

    /// <summary>Open slots for the same provider, returned with a 409 so the portal can offer alternatives.</summary>
    public async Task<IReadOnlyList<SlotDto>> RemainingOpeningsForAsync(int slotId, CancellationToken ct = default)
    {
        var providerId = await db.TimeSlots.Where(s => s.Id == slotId).Select(s => (int?)s.ProviderId).SingleOrDefaultAsync(ct);
        if (providerId is null) return [];

        var slots = await OpenSlots()
            .Where(s => s.ProviderId == providerId && s.Id != slotId)
            .OrderBy(s => s.StartUtc)
            .Take(20)
            .ToListAsync(ct);
        return slots.Select(s => s.ToDto()).ToList();
    }

    public async Task<SchedulingResult<IReadOnlyList<SlotDto>>> PublishAsync(
        Guid staffUserId, PublishSlotsRequest request, CancellationToken ct = default)
    {
        var provider = await db.Providers.SingleOrDefaultAsync(p => p.Id == request.ProviderId, ct);
        if (provider is null)
            return SchedulingResult<IReadOnlyList<SlotDto>>.NotFound($"Provider {request.ProviderId} was not found.");

        var now = clock.GetUtcNow().UtcDateTime;
        var windows = request.Slots
            .Select(w => (Start: DateTime.SpecifyKind(w.StartUtc.ToUniversalTime(), DateTimeKind.Utc),
                          End: DateTime.SpecifyKind(w.EndUtc.ToUniversalTime(), DateTimeKind.Utc)))
            .OrderBy(w => w.Start)
            .ToList();

        foreach (var w in windows)
        {
            if (w.End <= w.Start) return SchedulingResult<IReadOnlyList<SlotDto>>.Invalid("Each slot must end after it starts.");
            if (w.Start <= now) return SchedulingResult<IReadOnlyList<SlotDto>>.Invalid("Slots must start in the future.");
            if ((w.End - w.Start).TotalHours > 8) return SchedulingResult<IReadOnlyList<SlotDto>>.Invalid("A slot cannot be longer than 8 hours.");
        }
        for (var i = 1; i < windows.Count; i++)
        {
            if (windows[i].Start < windows[i - 1].End)
                return SchedulingResult<IReadOnlyList<SlotDto>>.Invalid("Submitted slots overlap each other.");
        }

        var min = windows[0].Start;
        var max = windows[^1].End;
        var existing = await db.TimeSlots
            .Where(s => s.ProviderId == provider.Id && s.StartUtc < max && s.EndUtc > min)
            .Select(s => new { s.StartUtc, s.EndUtc })
            .ToListAsync(ct);
        if (windows.Any(w => existing.Any(e => w.Start < e.EndUtc && w.End > e.StartUtc)))
            return SchedulingResult<IReadOnlyList<SlotDto>>.Invalid("One or more slots overlap slots already published for this provider.");

        var created = windows.Select(w => new TimeSlot
        {
            ProviderId = provider.Id,
            Provider = provider,
            StartUtc = w.Start,
            EndUtc = w.End,
            PublishedByUserId = staffUserId,
            PublishedAtUtc = now
        }).ToList();

        db.TimeSlots.AddRange(created);
        await db.SaveChangesAsync(ct);
        return SchedulingResult<IReadOnlyList<SlotDto>>.Ok(created.Select(s => s.ToDto()).ToList());
    }
}
