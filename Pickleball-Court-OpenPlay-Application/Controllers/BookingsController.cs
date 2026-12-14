using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pickleball_Court_OpenPlay_Application.Data;
using Pickleball_Court_OpenPlay_Application.Models;
using Pickleball_Court_OpenPlay_Application.Models.ViewModels;
using System.Timers;

namespace Pickleball_Court_OpenPlay_Application.Controllers
{
    [Authorize]
    public class BookingsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public BookingsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(currentUserId))
            {
                return Challenge();
            }

            var query = _context.CourtBookings
                .Include(b => b.Court)
                .Include(b => b.RequestedByUser)
                .Where(b => !b.IsArchived)
                .AsQueryable();

            if (User.IsInRole("CourtOwner"))
            {
                query = query.Where(b => b.Court != null && b.Court.OwnerId == currentUserId);
            }
            else if (!User.IsInRole("Admin"))
            {
                query = query.Where(b => b.RequestedByUserId == currentUserId);
            }

            var bookings = await query
                .OrderByDescending(b => b.BookingDate)
                .ThenBy(b => b.StartTime)
                .ToListAsync();

            return View(bookings);
        }

        [HttpGet]
        public async Task<IActionResult> Create(int? courtId)
        {
            if (!courtId.HasValue)
            {
                TempData["ErrorMessage"] = "Please select a court first to request a booking.";
                return RedirectToAction("Index", "Courts");
            }

            var court = await _context.Courts
                .FirstOrDefaultAsync(c => c.CourtId == courtId.Value && !c.IsArchived && c.IsAvailable);

            if (court == null)
            {
                TempData["ErrorMessage"] = "This court is currently unavailable for booking.";
                return RedirectToAction("Index", "Courts");
            }

            var defaultPayment = court.AcceptedPaymentMethod == "Online Payment"
                ? "Online Payment"
                : "Cash / On-site Payment";

            var model = new CourtBookingFormViewModel
            {
                CourtId = court.CourtId,
                CourtName = court.Name,
                Location = court.Location,
                HourlyRate = court.HourlyRate,
                OpenTime = court.OpenTime,
                CloseTime = court.CloseTime,
                CourtAcceptedPayment = court.AcceptedPaymentMethod,
                SelectedPaymentMethod = defaultPayment
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CourtBookingFormViewModel model)
        {
            var court = await _context.Courts
                .FirstOrDefaultAsync(c => c.CourtId == model.CourtId && !c.IsArchived && c.IsAvailable);

            if (court == null)
            {
                return NotFound();
            }

            model.CourtName = court.Name;
            model.Location = court.Location;
            model.HourlyRate = court.HourlyRate;
            model.OpenTime = court.OpenTime;
            model.CloseTime = court.CloseTime;
            model.CourtAcceptedPayment = court.AcceptedPaymentMethod;

            if (model.BookingDate.Date < DateTime.Today)
            {
                ModelState.AddModelError(nameof(model.BookingDate), "Booking date cannot be in the past.");
            }

            if (model.EndTime <= model.StartTime)
            {
                ModelState.AddModelError(nameof(model.EndTime), "End time must be after start time.");
            }

            if (model.StartTime < court.OpenTime || model.EndTime > court.CloseTime)
            {
                ModelState.AddModelError(nameof(model.StartTime),
                    $"Booking must be within operating hours ({court.OpenTime:c} - {court.CloseTime:c}).");
            }

            if (court.AcceptedPaymentMethod != "Both" && model.SelectedPaymentMethod != court.AcceptedPaymentMethod)
            {
                ModelState.AddModelError(nameof(model.SelectedPaymentMethod),
                    $"This court only accepts {court.AcceptedPaymentMethod}.");
            }

            var hasConflict = await _context.CourtBookings.AnyAsync(b =>
                b.CourtId == court.CourtId &&
                !b.IsArchived &&
                b.BookingDate.Date == model.BookingDate.Date &&
                (b.BookingStatus == "Pending" || b.BookingStatus == "Approved") &&
                model.StartTime < b.EndTime &&
                model.EndTime > b.StartTime);

            if (hasConflict)
            {
                ModelState.AddModelError(string.Empty,
                    "Schedule conflict: this court already has a pending or approved booking during the selected time window.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(currentUserId))
            {
                return Challenge();
            }

            var durationHours = (decimal)(model.EndTime - model.StartTime).TotalHours;
            var totalAmount = Math.Round(durationHours * court.HourlyRate, 2);

            var booking = new CourtBooking
            {
                CourtId = court.CourtId,
                RequestedByUserId = currentUserId,
                BookingDate = model.BookingDate.Date,
                StartTime = model.StartTime,
                EndTime = model.EndTime,
                TotalAmount = totalAmount,
                SelectedPaymentMethod = model.SelectedPaymentMethod,
                PaymentStatus = "Pending",
                BookingStatus = "Pending",
                Notes = model.Notes?.Trim(),
                IsArchived = false,
                CreatedAt = DateTime.Now
            };

            _context.CourtBookings.Add(booking);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Booking request submitted for {court.Name} (₱{totalAmount:N2}). Awaiting Court Owner approval.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "CourtOwner,Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            var booking = await _context.CourtBookings
                .Include(b => b.Court)
                .FirstOrDefaultAsync(b => b.CourtBookingId == id && !b.IsArchived);

            if (booking == null || booking.Court == null)
            {
                return NotFound();
            }

            var currentUserId = _userManager.GetUserId(User);
            if (!User.IsInRole("Admin") && booking.Court.OwnerId != currentUserId)
            {
                return Forbid();
            }

            var allowedStatuses = new[] { "Approved", "Rejected", "Completed" };
            if (!allowedStatuses.Contains(status))
            {
                return BadRequest();
            }

            if (status == "Approved")
            {
                var hasApprovedConflict = await _context.CourtBookings.AnyAsync(b =>
                    b.CourtBookingId != booking.CourtBookingId &&
                    b.CourtId == booking.CourtId &&
                    !b.IsArchived &&
                    b.BookingDate.Date == booking.BookingDate.Date &&
                    b.BookingStatus == "Approved" &&
                    booking.StartTime < b.EndTime &&
                    booking.EndTime > b.StartTime);

                if (hasApprovedConflict)
                {
                    TempData["ErrorMessage"] = "Cannot approve: another reservation is already approved for that exact time slot.";
                    return RedirectToAction(nameof(Index));
                }
            }

            booking.BookingStatus = status;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Booking #{booking.CourtBookingId} has been marked as {status}.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "CourtOwner,Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePayment(int id)
        {
            var booking = await _context.CourtBookings
                .Include(b => b.Court)
                .FirstOrDefaultAsync(b => b.CourtBookingId == id && !b.IsArchived);

            if (booking == null || booking.Court == null)
            {
                return NotFound();
            }

            var currentUserId = _userManager.GetUserId(User);
            if (!User.IsInRole("Admin") && booking.Court.OwnerId != currentUserId)
            {
                return Forbid();
            }

            booking.PaymentStatus = booking.PaymentStatus == "Paid" ? "Pending" : "Paid";
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Payment status for Booking #{booking.CourtBookingId} updated to {booking.PaymentStatus}.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var booking = await _context.CourtBookings
                .FirstOrDefaultAsync(b => b.CourtBookingId == id && !b.IsArchived);

            if (booking == null)
            {
                return NotFound();
            }

            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(currentUserId) || (booking.RequestedByUserId != currentUserId && !User.IsInRole("Admin")))
            {
                return Forbid();
            }

            if (booking.BookingStatus != "Pending")
            {
                TempData["ErrorMessage"] = "Only Pending booking requests can be cancelled.";
                return RedirectToAction(nameof(Index));
            }

            booking.BookingStatus = "Cancelled";
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Your court booking request has been cancelled.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "CourtOwner,Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Archive(int id)
        {
            var booking = await _context.CourtBookings
                .Include(b => b.Court)
                .FirstOrDefaultAsync(b => b.CourtBookingId == id && !b.IsArchived);

            if (booking == null || booking.Court == null)
            {
                return NotFound();
            }

            var currentUserId = _userManager.GetUserId(User);
            if (!User.IsInRole("Admin") && booking.Court.OwnerId != currentUserId)
            {
                return Forbid();
            }

            if (booking.BookingStatus == "Pending" || booking.BookingStatus == "Approved")
            {
                TempData["ErrorMessage"] = "Complete, reject, or cancel the booking before archiving it.";
                return RedirectToAction(nameof(Index));
            }

            booking.IsArchived = true;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Booking #{booking.CourtBookingId} has been archived to History.";
            return RedirectToAction(nameof(Index));
        }
    }
}

