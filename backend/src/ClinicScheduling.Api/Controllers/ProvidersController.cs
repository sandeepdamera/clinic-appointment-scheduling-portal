using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Data;
using ClinicScheduling.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicScheduling.Api.Controllers;

[ApiController]
[Route("api/providers")]
[Authorize]
public class ProvidersController(ClinicDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<ProviderDto>> List([FromQuery] string? specialty, CancellationToken ct)
    {
        var query = db.Providers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(specialty)) query = query.Where(p => p.Specialty == specialty);
        var providers = await query.OrderBy(p => p.FullName).ToListAsync(ct);
        return providers.Select(p => p.ToDto()).ToList();
    }
}
