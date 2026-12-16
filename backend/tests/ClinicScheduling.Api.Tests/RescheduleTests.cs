using System.Net;
using System.Net.Http.Json;
using ClinicScheduling.Api.Contracts;
using ClinicScheduling.Api.Domain;
using ClinicScheduling.Api.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ClinicScheduling.Api.Tests;

public class RescheduleTests(SqlServerFixture sql) : IntegrationTestBase(sql)
{
    [Fact]
    public async Task Reschedule_moves_booking_and_keeps_original_as_history()
    {
        var providerId = await Factory.CreateProviderAsync();
        var slots = await Factory.PublishSlotsAsync(providerId, count: 2);
        var patient = await Factory.RegisterPatientAsync();
        using var client = Factory.Authenticated(patient.Token);
        var original = await BookAsync(client, slots[0].Id);

        var response = await client.PostAsJsonAsync($"/api/appointments/{original.Id}/reschedule", new RescheduleRequest(slots[1].Id));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var moved = await response.Content.ReadFromJsonAsync<AppointmentDto>();
        moved!.Slot.Id.Should().Be(slots[1].Id);
        moved.Status.Should().Be(nameof(AppointmentStatus.Booked));

        await using var db = Factory.CreateDbContext();
        var old = await db.Appointments.SingleAsync(a => a.Id == original.Id);
        old.Status.Should().Be(AppointmentStatus.Rescheduled);
        old.RescheduledToAppointmentId.Should().Be(moved.Id);

        // The released slot is open again.
        var open = await client.GetFromJsonAsync<List<SlotDto>>($"/api/slots/available?providerId={providerId}");
        open!.Select(s => s.Id).Should().Contain(slots[0].Id).And.NotContain(slots[1].Id);
    }

    [Fact]
    public async Task Reschedule_to_a_taken_slot_returns_409_and_patient_keeps_original()
    {
        var providerId = await Factory.CreateProviderAsync();
        var slots = await Factory.PublishSlotsAsync(providerId, count: 3);
        var alice = await Factory.RegisterPatientAsync();
        var bob = await Factory.RegisterPatientAsync();
        using var aliceClient = Factory.Authenticated(alice.Token);
        using var bobClient = Factory.Authenticated(bob.Token);
        var aliceAppointment = await BookAsync(aliceClient, slots[0].Id);
        await BookAsync(bobClient, slots[1].Id);

        var response = await aliceClient.PostAsJsonAsync(
            $"/api/appointments/{aliceAppointment.Id}/reschedule", new RescheduleRequest(slots[1].Id));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var conflict = await response.Content.ReadFromJsonAsync<SlotConflictResponse>();
        conflict!.RemainingOpenings.Select(s => s.Id).Should().Equal(slots[2].Id);

        await using var db = Factory.CreateDbContext();
        var aliceRows = await db.Appointments.Where(a => a.PatientId == alice.User.Id).ToListAsync();
        aliceRows.Should().ContainSingle()
            .Which.Should().Match<Appointment>(a => a.SlotId == slots[0].Id && a.Status == AppointmentStatus.Booked);
    }

    [Fact]
    public async Task Failure_while_releasing_original_rolls_back_the_new_reservation()
    {
        // Use a host whose DbContext throws when the original appointment is being released.
        await using var faulty = new ClinicApiFactory(Sql.CreateDatabaseConnectionString(), new FailOnReleaseInterceptor());
        _ = faulty.Server; // boot the host so the database is migrated
        var providerId = await faulty.CreateProviderAsync();
        var slots = await faulty.PublishSlotsAsync(providerId, count: 2);
        var patient = await faulty.RegisterPatientAsync();
        using var client = faulty.Authenticated(patient.Token);
        var original = await BookAsync(client, slots[0].Id);

        var response = await client.PostAsJsonAsync($"/api/appointments/{original.Id}/reschedule", new RescheduleRequest(slots[1].Id));

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);

        await using var db = faulty.CreateDbContext();
        var rows = await db.Appointments.Where(a => a.PatientId == patient.User.Id).ToListAsync();
        rows.Should().ContainSingle("the reservation of the new slot must be rolled back")
            .Which.Should().Match<Appointment>(a => a.Id == original.Id && a.Status == AppointmentStatus.Booked);
        (await db.Appointments.AnyAsync(a => a.SlotId == slots[1].Id)).Should().BeFalse();
    }

    [Fact]
    public async Task Patient_cannot_reschedule_someone_elses_appointment()
    {
        var providerId = await Factory.CreateProviderAsync();
        var slots = await Factory.PublishSlotsAsync(providerId, count: 2);
        var owner = await Factory.RegisterPatientAsync();
        var intruder = await Factory.RegisterPatientAsync();
        using var ownerClient = Factory.Authenticated(owner.Token);
        using var intruderClient = Factory.Authenticated(intruder.Token);
        var appointment = await BookAsync(ownerClient, slots[0].Id);

        var response = await intruderClient.PostAsJsonAsync(
            $"/api/appointments/{appointment.Id}/reschedule", new RescheduleRequest(slots[1].Id));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static async Task<AppointmentDto> BookAsync(HttpClient client, int slotId)
    {
        var response = await client.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slotId, "Follow-up"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<AppointmentDto>())!;
    }

    /// <summary>Simulates a database failure on the second step of a reschedule.</summary>
    private sealed class FailOnReleaseInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var releasing = eventData.Context!.ChangeTracker.Entries<Appointment>()
                .Any(e => e.State == EntityState.Modified && e.Entity.Status == AppointmentStatus.Rescheduled);
            if (releasing) throw new InvalidOperationException("Simulated failure while releasing the original appointment.");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
