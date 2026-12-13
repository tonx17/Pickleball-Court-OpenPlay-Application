using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Pickleball_Court_OpenPlay_Application.Models
{
    public class CourtBooking
    {
        [Key]
        public int CourtBookingId { get; set; }

        [Required]
        public int CourtId { get; set; }

        [ForeignKey(nameof(CourtId))]
        public Court? Court { get; set; }

        [Required]
        public string RequestedByUserId { get; set; } = string.Empty;

        [ForeignKey(nameof(RequestedByUserId))]
        public ApplicationUser? RequestedByUser { get; set; }
    }
}
