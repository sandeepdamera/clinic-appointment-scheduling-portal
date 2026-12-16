using ClinicScheduling.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicScheduling.Api.Data;

public class ClinicDbContext(DbContextOptions<ClinicDbContext> options) : DbContext(options)
{
    /// <summary>Name of the filtered unique index that prevents double bookings.</summary>
    public const string OneActiveReservationPerSlotIndex = "UX_Appointments_SlotId_Active";

    public DbSet<User> Users => Set<User>();
    public DbSet<Provider> Providers => Set<Provider>();
    public DbSet<TimeSlot> TimeSlots => Set<TimeSlot>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.Property(u => u.Email).HasMaxLength(256);
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.FullName).HasMaxLength(200);
            e.Property(u => u.Role).HasMaxLength(20);
        });

        modelBuilder.Entity<Provider>(e =>
        {
            e.Property(p => p.FullName).HasMaxLength(200);
            e.Property(p => p.Specialty).HasMaxLength(100);
            e.Property(p => p.Location).HasMaxLength(200);
        });

        modelBuilder.Entity<TimeSlot>(e =>
        {
            e.HasOne(s => s.Provider).WithMany(p => p.Slots).HasForeignKey(s => s.ProviderId);
            e.HasIndex(s => new { s.ProviderId, s.StartUtc }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_TimeSlots_EndAfterStart", "[EndUtc] > [StartUtc]"));
        });

        modelBuilder.Entity<Appointment>(e =>
        {
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(a => a.Reason).HasMaxLength(500);
            e.HasOne(a => a.Slot).WithMany(s => s.Appointments).HasForeignKey(a => a.SlotId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Patient).WithMany().HasForeignKey(a => a.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            // One active reservation per slot. Cancelled/Rescheduled rows fall outside the filter,
            // so history is retained and the slot can be booked again.
            e.HasIndex(a => a.SlotId)
                .IsUnique()
                .HasFilter("[Status] = 'Booked'")
                .HasDatabaseName(OneActiveReservationPerSlotIndex);

            e.HasIndex(a => new { a.PatientId, a.Status });
        });
    }
}
