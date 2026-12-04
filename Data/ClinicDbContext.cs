using ClinicReservationSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace ClinicReservationSystem.Data;

public class ClinicDbContext(DbContextOptions<ClinicDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ChangeRequest> ChangeRequests => Set<ChangeRequest>();
    public DbSet<WaitTime> WaitTimes => Set<WaitTime>();
    public DbSet<ClinicClosure> ClinicClosures => Set<ClinicClosure>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>().HasKey(x => x.AppUserId);
        modelBuilder.Entity<AppUser>().Property(x => x.Username).HasMaxLength(80).IsRequired();
        modelBuilder.Entity<AppUser>().Property(x => x.PasswordHash).IsRequired();
        modelBuilder.Entity<AppUser>().Property(x => x.Role).HasMaxLength(20).IsRequired();
        modelBuilder.Entity<AppUser>().Property(x => x.SecurityStamp).HasMaxLength(64).IsRequired();
        modelBuilder.Entity<AppUser>().Property(x => x.Email).HasMaxLength(254);
        modelBuilder.Entity<AppUser>().HasIndex(x => x.Email).IsUnique();
        modelBuilder.Entity<AppUser>().Property(x => x.VerificationTokenExpiresAt)
            .HasColumnType("timestamp without time zone");
        modelBuilder.Entity<AppUser>().Property(x => x.ResetTokenExpiresAt)
            .HasColumnType("timestamp without time zone");
        modelBuilder.Entity<AppUser>().HasIndex(x => x.Username).IsUnique();
        modelBuilder.Entity<AppUser>().HasOne(x => x.Patient).WithMany()
            .HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Patient>().HasKey(x => x.PatientId);
        modelBuilder.Entity<Patient>().Property(x => x.Name).HasMaxLength(100).IsRequired();
        modelBuilder.Entity<Patient>().Property(x => x.Contact).HasMaxLength(200);
        modelBuilder.Entity<Department>().HasKey(x => x.DepartmentId);
        modelBuilder.Entity<Department>().Property(x => x.DepartmentName).HasMaxLength(50).IsRequired();
        modelBuilder.Entity<Department>().HasIndex(x => x.DepartmentName).IsUnique();
        modelBuilder.Entity<Department>().Property(x => x.IsActive).HasDefaultValue(true);

        modelBuilder.Entity<Reservation>().HasKey(x => x.ReservationId);
        modelBuilder.Entity<Reservation>().Property(x => x.ReservationDateTime)
            .HasColumnType("timestamp without time zone");
        modelBuilder.Entity<Reservation>().HasOne(x => x.Patient)
            .WithMany(x => x.Reservations).HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Reservation>().HasOne(x => x.Department)
            .WithMany(x => x.Reservations).HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Reservation>().HasIndex(x => new {x.DepartmentId, x.ReservationDateTime, x.ReservationStatus});
        modelBuilder.Entity<Reservation>().HasIndex(x => new {x.PatientId, x.ReservationDateTime});

        modelBuilder.Entity<ChangeRequest>().HasKey(x => x.ChangeRequestId);
        modelBuilder.Entity<ChangeRequest>().Property(x => x.ChangeContent).HasMaxLength(500).IsRequired();
        modelBuilder.Entity<ChangeRequest>().Property(x => x.RequestedReservationDateTime)
            .HasColumnType("timestamp without time zone");
        modelBuilder.Entity<ChangeRequest>().Property(x => x.CreatedAt)
            .HasColumnType("timestamp without time zone");
        modelBuilder.Entity<ChangeRequest>().HasOne(x => x.Reservation)
            .WithMany(x => x.ChangeRequests).HasForeignKey(x => x.ReservationId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ChangeRequest>().HasOne(x => x.RequestedDepartment)
            .WithMany().HasForeignKey(x => x.RequestedDepartmentId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<WaitTime>().HasKey(x => x.WaitTimeId);
        modelBuilder.Entity<WaitTime>().Property(x => x.UpdatedAt)
            .HasColumnType("timestamp without time zone");
        modelBuilder.Entity<WaitTime>().HasOne(x => x.Department)
            .WithMany(x => x.WaitTimes).HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<WaitTime>().Property(x => x.IsPublished).HasDefaultValue(false);

        modelBuilder.Entity<ClinicClosure>().HasKey(x => x.ClinicClosureId);
        modelBuilder.Entity<ClinicClosure>().Property(x => x.Date)
            .HasColumnType("timestamp without time zone");
        modelBuilder.Entity<ClinicClosure>().Property(x => x.SlotStartAt)
            .HasColumnType("timestamp without time zone");
        modelBuilder.Entity<ClinicClosure>().Property(x => x.Reason).HasMaxLength(200).IsRequired();
        modelBuilder.Entity<ClinicClosure>().HasOne(x => x.Department)
            .WithMany(x => x.Closures).HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ClinicClosure>().HasIndex(x => new {x.Date, x.DepartmentId, x.SlotStartAt});
    }
}
