using ClinicScheduling.Api.Domain;
using Microsoft.AspNetCore.Authorization;

namespace ClinicScheduling.Api.Auth;

public static class Policies
{
    public const string PatientOnly = nameof(PatientOnly);
    public const string StaffOnly = nameof(StaffOnly);

    public static void Register(AuthorizationOptions options)
    {
        options.AddPolicy(PatientOnly, p => p.RequireAuthenticatedUser().RequireRole(Roles.Patient));
        options.AddPolicy(StaffOnly, p => p.RequireAuthenticatedUser().RequireRole(Roles.Staff));
    }
}
