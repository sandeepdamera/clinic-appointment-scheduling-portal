using System.Net;
using System.Net.Http.Json;
using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Domain;
using ClinicScheduling.Api.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace ClinicScheduling.Api.Tests;

public class BookingTests(SqlServerFixture sql) : IntegrationTestBase(sql)
{
    [Fact]
    public async Task Booking_a_taken_slot_returns_409_with_remaining_openings()
    {
        var providerId = await Factory.CreateProviderAsync();
        var slots = await Factory.PublishSlotsAsync(providerId, count: 4);
        var first = await Factory.RegisterPatientAsync();
        var second = await Factory.RegisterPatientAsync();

        using var firstClient = Factory.Authenticated(first.Token);
        (await firstClient.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slots[0].Id, null)))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        using var secondClient = Factory.Authenticated(second.Token);
        var response = await secondClient.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slots[0].Id, null));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var conflict = await response.Content.ReadFromJsonAsync<SlotConflictResponse>();
        conflict!.RemainingOpenings.Select(s => s.Id).Should().BeEquivalentTo(slots.Skip(1).Select(s => s.Id));
    }

    [Fact]
    public async Task Cancelled_appointment_is_retained_and_slot_can_be_booked_again()
    {
        var providerId = await Factory.CreateProviderAsync();
        var slot = (await Factory.PublishSlotsAsync(providerId, count: 1)).Single();
        var first = await Factory.RegisterPatientAsync();
        var second = await Factory.RegisterPatientAsync();

        using var firstClient = Factory.Authenticated(first.Token);
        var booked = await (await firstClient.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slot.Id, null)))
            .Content.ReadFromJsonAsync<AppointmentDto>();
        (await firstClient.PostAsync($"/api/appointments/{booked!.Id}/cancel", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        using var secondClient = Factory.Authenticated(second.Token);
        (await secondClient.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slot.Id, null)))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        await using var db = Factory.CreateDbContext();
        var rows = await db.Appointments.Where(a => a.SlotId == slot.Id).ToListAsync();
        rows.Should().HaveCount(2);
        rows.Should().ContainSingle(a => a.Status == AppointmentStatus.Cancelled && a.PatientId == first.User.Id);
        rows.Should().ContainSingle(a => a.Status == AppointmentStatus.Booked && a.PatientId == second.User.Id);
    }

    [Fact]
    public async Task Booked_slot_disappears_from_availability_search()
    {
        var providerId = await Factory.CreateProviderAsync();
        var slots = await Factory.PublishSlotsAsync(providerId, count: 2);
        var patient = await Factory.RegisterPatientAsync();
        using var client = Factory.Authenticated(patient.Token);

        await client.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slots[0].Id, null));

        var open = await client.GetFromJsonAsync<List<SlotDto>>($"/api/slots/available?providerId={providerId}");
        open!.Select(s => s.Id).Should().Equal(slots[1].Id);
    }

    [Fact]
    public async Task Booking_an_unknown_slot_returns_404()
    {
        var patient = await Factory.RegisterPatientAsync();
        using var client = Factory.Authenticated(patient.Token);

        var response = await client.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(999_999, null));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Times_are_returned_as_utc()
    {
        var providerId = await Factory.CreateProviderAsync();
        await Factory.PublishSlotsAsync(providerId, count: 1);
        var patient = await Factory.RegisterPatientAsync();
        using var client = Factory.Authenticated(patient.Token);

        var json = await client.GetStringAsync($"/api/slots/available?providerId={providerId}");

        // Without an explicit "Z", browsers would read the time as local and shift every slot.
        json.Should().MatchRegex("\"startUtc\":\"[^\"]+Z\"");
    }
}
