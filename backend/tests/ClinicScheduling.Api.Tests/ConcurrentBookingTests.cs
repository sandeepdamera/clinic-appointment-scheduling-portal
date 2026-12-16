using System.Net;
using System.Net.Http.Json;
using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Domain;
using ClinicScheduling.Api.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace ClinicScheduling.Api.Tests;

public class ConcurrentBookingTests(SqlServerFixture sql) : IntegrationTestBase(sql)
{
    private const int PatientCount = 20;

    [Fact]
    public async Task Twenty_concurrent_bookings_for_one_slot_yield_one_201_and_nineteen_409s()
    {
        // Arrange: one open slot and 20 distinct patient accounts.
        var providerId = await Factory.CreateProviderAsync();
        var slot = (await Factory.PublishSlotsAsync(providerId, count: 1)).Single();

        var patients = await Task.WhenAll(Enumerable.Range(0, PatientCount).Select(_ => Factory.RegisterPatientAsync()));
        var clients = patients.Select(p => (Patient: p, Client: Factory.Authenticated(p.Token))).ToList();

        // Act: release all 20 requests at the same moment.
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = clients.Select(async c =>
        {
            await gate.Task;
            var response = await c.Client.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slot.Id, "Annual physical"));
            return (c.Patient, Response: response);
        }).ToList();
        gate.SetResult();
        var results = await Task.WhenAll(requests);

        // Assert: exactly one confirmation, everyone else told the slot is taken.
        results.Select(r => r.Response.StatusCode).Should()
            .HaveCount(PatientCount)
            .And.ContainSingle(s => s == HttpStatusCode.Created)
            .And.Contain(s => s == HttpStatusCode.Conflict);
        results.Count(r => r.Response.StatusCode == HttpStatusCode.Conflict).Should().Be(PatientCount - 1);

        var winner = results.Single(r => r.Response.StatusCode == HttpStatusCode.Created);
        var confirmation = await winner.Response.Content.ReadFromJsonAsync<AppointmentDto>();
        confirmation!.PatientId.Should().Be(winner.Patient.User.Id);
        confirmation.Slot.Id.Should().Be(slot.Id);

        foreach (var loser in results.Where(r => r.Response.StatusCode == HttpStatusCode.Conflict))
        {
            var body = await loser.Response.Content.ReadFromJsonAsync<SlotConflictResponse>();
            body!.SlotId.Should().Be(slot.Id);
        }

        // The database holds a single active reservation, owned by the confirmed patient.
        await using var db = Factory.CreateDbContext();
        var active = await db.Appointments.Where(a => a.SlotId == slot.Id && a.Status == AppointmentStatus.Booked).ToListAsync();
        active.Should().ContainSingle()
            .Which.PatientId.Should().Be(winner.Patient.User.Id);

        foreach (var (_, client) in clients) client.Dispose();
    }
}
