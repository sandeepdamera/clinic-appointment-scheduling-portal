using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Data;
using ClinicScheduling.Api.Domain;
using FluentAssertions;

namespace ClinicScheduling.Api.Tests.Infrastructure;

/// <summary>Small helpers so tests read as scenarios rather than HTTP plumbing.</summary>
public static class ApiClient
{
    public static HttpClient Authenticated(this ClinicApiFactory factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static async Task<AuthResponse> RegisterPatientAsync(this ClinicApiFactory factory, string? email = null)
    {
        using var client = factory.CreateClient();
        email ??= $"patient-{Guid.NewGuid():N}@example.test";
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "Passw0rd!Test", $"Patient {email[..12]}"));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    public static async Task<AuthResponse> LoginStaffAsync(this ClinicApiFactory factory)
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(DbSeeder.StaffEmail, DbSeeder.StaffPassword));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    public static async Task<int> CreateProviderAsync(this ClinicApiFactory factory, string name = "Dr. Test")
    {
        await using var db = factory.CreateDbContext();
        var provider = new Provider { FullName = name, Specialty = "Family Medicine", Location = "Suite 1" };
        db.Providers.Add(provider);
        await db.SaveChangesAsync();
        return provider.Id;
    }

    /// <summary>Publishes consecutive 30-minute slots through the staff-only API.</summary>
    public static async Task<IReadOnlyList<SlotDto>> PublishSlotsAsync(this ClinicApiFactory factory, int providerId, int count, int daysAhead = 3)
    {
        var staff = await factory.LoginStaffAsync();
        using var client = factory.Authenticated(staff.Token);
        var start = DateTime.UtcNow.Date.AddDays(daysAhead).AddHours(14);
        var windows = Enumerable.Range(0, count)
            .Select(i => new SlotWindow(start.AddMinutes(30 * i), start.AddMinutes(30 * (i + 1))))
            .ToList();

        var response = await client.PostAsJsonAsync("/api/slots", new PublishSlotsRequest(providerId, windows));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<List<SlotDto>>())!;
    }
}
