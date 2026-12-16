using ClinicScheduling.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClinicScheduling.Api.Data;

/// <summary>Seeds a staff account, a few providers and two weeks of slots for local development.</summary>
public static class DbSeeder
{
    public const string StaffEmail = "staff@clinic.local";
    public const string StaffPassword = "Staff#2025";
    public const string DemoPatientEmail = "patient@clinic.local";
    public const string DemoPatientPassword = "Patient#2025";

    public static async Task SeedAsync(ClinicDbContext db, IPasswordHasher<User> hasher, TimeProvider clock, bool includeDemoData)
    {
        if (!await db.Users.AnyAsync(u => u.Email == StaffEmail))
        {
            var staff = new User { Email = StaffEmail, FullName = "Front Desk", Role = Roles.Staff };
            staff.PasswordHash = hasher.HashPassword(staff, StaffPassword);
            db.Users.Add(staff);
            await db.SaveChangesAsync();
        }

        if (!includeDemoData || await db.Providers.AnyAsync())
            return;

        var patient = new User { Email = DemoPatientEmail, FullName = "Demo Patient", Role = Roles.Patient };
        patient.PasswordHash = hasher.HashPassword(patient, DemoPatientPassword);
        db.Users.Add(patient);

        var providers = new[]
        {
            new Provider { FullName = "Dr. Maya Patel", Specialty = "Family Medicine", Location = "Suite 100" },
            new Provider { FullName = "Dr. Daniel Okafor", Specialty = "Pediatrics", Location = "Suite 210" },
            new Provider { FullName = "Dr. Laura Chen", Specialty = "Dermatology", Location = "Suite 305" },
        };
        db.Providers.AddRange(providers);
        await db.SaveChangesAsync();

        var staffId = await db.Users.Where(u => u.Email == StaffEmail).Select(u => u.Id).SingleAsync();
        var today = clock.GetUtcNow().UtcDateTime.Date;
        for (var day = 1; day <= 14; day++)
        {
            var date = today.AddDays(day);
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            foreach (var provider in providers)
            {
                // 14:00–17:00 UTC in 30-minute visits.
                for (var start = date.AddHours(14); start < date.AddHours(17); start = start.AddMinutes(30))
                {
                    db.TimeSlots.Add(new TimeSlot
                    {
                        ProviderId = provider.Id,
                        StartUtc = start,
                        EndUtc = start.AddMinutes(30),
                        PublishedByUserId = staffId
                    });
                }
            }
        }
        await db.SaveChangesAsync();
    }
}
