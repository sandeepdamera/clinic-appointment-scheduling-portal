using ClinicScheduling.Api.Auth;
using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Data;
using ClinicScheduling.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicScheduling.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(ClinicDbContext db, IPasswordHasher<User> hasher, TokenService tokens) : ControllerBase
{
    /// <summary>Self-service registration. Always creates a Patient; staff accounts are provisioned by the clinic.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            return Problem("An account with this email already exists.", statusCode: StatusCodes.Status409Conflict);

        var user = new User { Email = email, FullName = request.FullName.Trim(), Role = Roles.Patient };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Problem("An account with this email already exists.", statusCode: StatusCodes.Status409Conflict);
        }

        var (token, expires) = tokens.CreateToken(user);
        return StatusCode(StatusCodes.Status201Created, new AuthResponse(token, expires, ToDto(user)));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            return Problem("Invalid email or password.", statusCode: StatusCodes.Status401Unauthorized);

        var (token, expires) = tokens.CreateToken(user);
        return Ok(new AuthResponse(token, expires, ToDto(user)));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
    {
        var id = User.GetUserId();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct);
        return user is null ? NotFound() : ToDto(user);
    }

    private static UserDto ToDto(User u) => new(u.Id, u.Email, u.FullName, u.Role);
}
