using System.Net;
using System.Net.Http.Json;
using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Tests.Infrastructure;
using FluentAssertions;

namespace ClinicScheduling.Api.Tests;

public class AuthorizationTests(SqlServerFixture sql) : IntegrationTestBase(sql)
{
    [Fact]
    public async Task Anonymous_requests_are_rejected()
    {
        using var client = Factory.CreateClient();
        (await client.GetAsync("/api/appointments")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/slots/available")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Patients_cannot_publish_slots_but_staff_can()
    {
        var providerId = await Factory.CreateProviderAsync();
        var patient = await Factory.RegisterPatientAsync();
        using var patientClient = Factory.Authenticated(patient.Token);
        var start = DateTime.UtcNow.Date.AddDays(5).AddHours(15);
        var request = new PublishSlotsRequest(providerId, [new SlotWindow(start, start.AddMinutes(30))]);

        (await patientClient.PostAsJsonAsync("/api/slots", request)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var staff = await Factory.LoginStaffAsync();
        using var staffClient = Factory.Authenticated(staff.Token);
        (await staffClient.PostAsJsonAsync("/api/slots", request)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Staff_cannot_publish_overlapping_slots()
    {
        var providerId = await Factory.CreateProviderAsync();
        await Factory.PublishSlotsAsync(providerId, count: 1, daysAhead: 4);
        var staff = await Factory.LoginStaffAsync();
        using var staffClient = Factory.Authenticated(staff.Token);
        var start = DateTime.UtcNow.Date.AddDays(4).AddHours(14).AddMinutes(15);

        var response = await staffClient.PostAsJsonAsync("/api/slots",
            new PublishSlotsRequest(providerId, [new SlotWindow(start, start.AddMinutes(30))]));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Patients_see_only_their_own_appointments()
    {
        var providerId = await Factory.CreateProviderAsync();
        var slots = await Factory.PublishSlotsAsync(providerId, count: 2);
        var alice = await Factory.RegisterPatientAsync();
        var bob = await Factory.RegisterPatientAsync();
        using var aliceClient = Factory.Authenticated(alice.Token);
        using var bobClient = Factory.Authenticated(bob.Token);

        var aliceBooking = await (await aliceClient.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slots[0].Id, null)))
            .Content.ReadFromJsonAsync<AppointmentDto>();
        await bobClient.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slots[1].Id, null));

        var bobList = await bobClient.GetFromJsonAsync<List<AppointmentDto>>("/api/appointments");
        bobList!.Should().ContainSingle().Which.PatientId.Should().Be(bob.User.Id);

        (await bobClient.GetAsync($"/api/appointments/{aliceBooking!.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bobClient.PostAsync($"/api/appointments/{aliceBooking.Id}/cancel", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var staff = await Factory.LoginStaffAsync();
        using var staffClient = Factory.Authenticated(staff.Token);
        var all = await staffClient.GetFromJsonAsync<List<AppointmentDto>>("/api/appointments");
        all!.Should().HaveCount(2);
    }

    [Fact]
    public async Task Staff_cannot_book_appointments()
    {
        var providerId = await Factory.CreateProviderAsync();
        var slot = (await Factory.PublishSlotsAsync(providerId, count: 1)).Single();
        var staff = await Factory.LoginStaffAsync();
        using var staffClient = Factory.Authenticated(staff.Token);

        (await staffClient.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slot.Id, null)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401()
    {
        var patient = await Factory.RegisterPatientAsync();
        using var client = Factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(patient.User.Email, "wrong-password"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
