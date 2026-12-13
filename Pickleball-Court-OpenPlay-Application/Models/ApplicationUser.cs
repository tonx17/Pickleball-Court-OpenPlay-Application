using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Pickleball_Court_OpenPlay_Application.Models
{
    public class ApplicationUser : IdentityUser
    {
        [Required(ErrorMessage = "Full name is required.")]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        // Player-specific profile attribute: "Beginner", "Intermediate", "Advanced" (nullable for non-players)
        [StringLength(30)]
        public string? SkillLevel { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Navigation Properties
        public ICollection<Court> OwnedCourts { get; set; } = new List<Court>();
        public ICollection<OpenPlaySession> OrganizedSessions { get; set; } = new List<OpenPlaySession>();
        public ICollection<SessionParticipant> SessionParticipations { get; set; } = new List<SessionParticipant>();
        public ICollection<CourtBooking> CourtBookings { get; set; } = new List<CourtBooking>();
    }
}
