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

        public DateTime BookingDate { get; set; } = DateTime.Now;

        [Required]
        [StringLength(30)]
        public string BookingStatus { get; set; } = "Pending";

        [Required]
        [StringLength(30)]
        public string PaymentStatus { get; set; } = "Pending";

        [Required]
        [Range(0, 10000)]
        [Column(TypeName = "decimal(10,2)")]
        public decimal TotalAmount { get; set; }

        public bool IsArchived { get; set; } = false;
    }
}
