using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Pickleball_Court_OpenPlay_Application.Models;

namespace Pickleball_Court_OpenPlay_Application.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Court> Courts => Set<Court>();
        public DbSet<OpenPlaySession> OpenPlaySessions => Set<OpenPlaySession>();
        public DbSet<SessionParticipant> SessionParticipants => Set<SessionParticipant>();
        public DbSet<CourtBooking> CourtBookings => Set<CourtBooking>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Required for ASP.NET Core Identity primary keys and tables
            base.OnModelCreating(modelBuilder);

            // Prevent duplicate registrations for the same player in the same session
            modelBuilder.Entity<SessionParticipant>()
                .HasIndex(sp => new { sp.SessionId, sp.PlayerId })
                .IsUnique();

            // Configure foreign keys with DeleteBehavior.Restrict to prevent SQL Server cascade cycles
            modelBuilder.Entity<Court>()
                .HasOne(c => c.Owner)
                .WithMany(u => u.OwnedCourts)
                .HasForeignKey(c => c.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<OpenPlaySession>()
                .HasOne(s => s.Organizer)
                .WithMany(u => u.OrganizedSessions)
                .HasForeignKey(s => s.OrganizerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<OpenPlaySession>()
                .HasOne(s => s.Court)
                .WithMany(c => c.OpenPlaySessions)
                .HasForeignKey(s => s.CourtId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<SessionParticipant>()
                .HasOne(sp => sp.Session)
                .WithMany(s => s.Participants)
                .HasForeignKey(sp => sp.SessionId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<SessionParticipant>()
                .HasOne(sp => sp.Player)
                .WithMany(u => u.SessionParticipations)
                .HasForeignKey(sp => sp.PlayerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CourtBooking>()
                .HasOne(cb => cb.Court)
                .WithMany(c => c.CourtBookings)
                .HasForeignKey(cb => cb.CourtId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CourtBooking>()
                .HasOne(cb => cb.RequestedByUser)
                .WithMany(u => u.CourtBookings)
                .HasForeignKey(cb => cb.RequestedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
