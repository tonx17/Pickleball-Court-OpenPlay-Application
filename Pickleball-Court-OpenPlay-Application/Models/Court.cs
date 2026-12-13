using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Pickleball_Court_OpenPlay_Application.Models
{
    public class Court
    {
        [Key]
        public int CourtId { get; set; }

        [Required]
        public string OwnerId { get; set; } = string.Empty;

        [ForeignKey(nameof(OwnerId))]
        public ApplicationUser? Owner { get; set; }

        [Required]
        [StringLength(150)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [StringLength(250)]
        public string Location { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string CourtType { get; set; } = string.Empty;

        [Required]
        [Range(0, 10000)]
        [Column(TypeName = "decimal(10,2)")]
        public decimal HourlyRate { get; set; }

        [Required]
        [DataType(DataType.Time)]
        public TimeSpan OpenTime { get; set; }

        [Required]
        [DataType(DataType.Time)]
        public TimeSpan CloseTime { get; set; }

        [Required]
        [StringLength(50)]
        public string AcceptedPaymentMethod { get; set; } = "Cash / On-site Payment";

        [StringLength(500)]
        public string? Description { get; set; }

        public bool IsAvailable { get; set; } = true;

        public bool IsArchived { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public ICollection<OpenPlaySession> OpenPlaySessions { get; set; } = new List<OpenPlaySession>();
        public ICollection<CourtBooking> CourtBookings { get; set; } = new List<CourtBooking>();
    }
}
