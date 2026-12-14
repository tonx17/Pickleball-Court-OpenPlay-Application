using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pickleball_Court_OpenPlay_Application.Data;
using Pickleball_Court_OpenPlay_Application.Models;
using Pickleball_Court_OpenPlay_Application.Models.ViewModels;
using Pickleball_Court_OpenPlay_Application.Services;

namespace Pickleball_Court_OpenPlay_Application.Controllers
{
    [Authorize]
    public class ParticipationController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SessionStatusService _sessionStatusService;

        public ParticipationController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            SessionStatusService sessionStatusService)
        {
            _context = context;
            _userManager = userManager;
            _sessionStatusService = sessionStatusService;
        }

        // GET: /Participation/MySessions
        [HttpGet]
        [Authorize(Roles = "Player")]
        public async Task<IActionResult> MySessions()
        {
            await _sessionStatusService.UpdateExpiredSessionsAsync();

            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(currentUserId))
            {
                return Challenge();
            }

            var participations = await _context.SessionParticipants
                .Include(p => p.Session)
                    .ThenInclude(s => s!.Court)
                .Include(p => p.Session)
                    .ThenInclude(s => s!.Organizer)
                .Include(p => p.Session)
                    .ThenInclude(s => s!.Participants)
                .Where(p => p.PlayerId == currentUserId && p.Session != null && !p.Session.IsArchived)
                .OrderBy(p => p.Session!.Status == "Completed" || p.Session.Status == "Cancelled")
                .ThenBy(p => p.Session!.SessionDate)
                .ThenBy(p => p.Session!.StartTime)
                .ToListAsync();

            return View(participations);
        }

        // POST: /Participation/Join
        [HttpPost]
        [Authorize(Roles = "Player")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Join(int sessionId, string selectedPaymentMethod)
        {
            await _sessionStatusService.UpdateExpiredSessionsAsync();

            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(currentUserId))
            {
                return Challenge();
            }

            var session = await _context.OpenPlaySessions
                .Include(s => s.Participants)
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null)
            {
                TempData["ErrorMessage"] = "Open Play session was not found.";
                return RedirectToAction(nameof(MySessions));
            }

            if (session.IsArchived || session.Status == "Cancelled" || session.Status == "Completed")
            {
                var stateLabel = session.IsArchived ? "archived" : session.Status.ToLower();
                TempData["ErrorMessage"] = $"Registration is closed because this session is {stateLabel}.";
                return RedirectToAction(nameof(MySessions));
            }

            var existing = session.Participants.FirstOrDefault(p => p.PlayerId == currentUserId);
            if (existing != null && existing.ParticipationStatus == "Going")
            {
                TempData["ErrorMessage"] = "You have already joined this Open Play session.";
                return RedirectToAction(nameof(MySessions));
            }

            if (session.AvailableSlots <= 0)
            {
                TempData["ErrorMessage"] = "All slots for this Open Play session are currently filled.";
                return RedirectToAction(nameof(MySessions));
            }

            string resolvedPaymentMethod;
            if (session.AcceptedPaymentMethod == "Both")
            {
                var candidate = selectedPaymentMethod?.Trim();
                if (candidate != "Online Payment" && candidate != "Cash / On-site Payment")
                {
                    TempData["ErrorMessage"] = "Please select a valid payment method.";
                    return RedirectToAction(nameof(MySessions));
                }
                resolvedPaymentMethod = candidate;
            }
            else
            {
                resolvedPaymentMethod = session.AcceptedPaymentMethod;
            }

            if (existing != null)
            {
                existing.ParticipationStatus = "Going";
                existing.SelectedPaymentMethod = resolvedPaymentMethod;
                existing.UpdatedAt = DateTime.Now;
                TempData["SuccessMessage"] = $"You have rejoined '{session.Title}' ({resolvedPaymentMethod}).";
            }
            else
            {
                var participant = new SessionParticipant
                {
                    SessionId = session.SessionId,
                    PlayerId = currentUserId,
                    ParticipationStatus = "Going",
                    SelectedPaymentMethod = resolvedPaymentMethod,
                    PaymentStatus = "Pending",
                    JoinedAt = DateTime.Now
                };

                _context.SessionParticipants.Add(participant);
                TempData["SuccessMessage"] = $"Successfully joined '{session.Title}' ({resolvedPaymentMethod}).";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(MySessions));
        }

        // POST: /Participation/UpdateStatus
        [HttpPost]
        [Authorize(Roles = "Player")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int sessionId, string participationStatus, string? returnTo = null)
        {
            await _sessionStatusService.UpdateExpiredSessionsAsync();

            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(currentUserId))
            {
                return Challenge();
            }

            var targetStatus = participationStatus?.Trim();
            if (targetStatus != "Going" && targetStatus != "Withdrawn")
            {
                TempData["ErrorMessage"] = "Invalid participation status requested.";
                return RedirectAfterStatusUpdate(sessionId, returnTo);
            }

            var session = await _context.OpenPlaySessions
                .Include(s => s.Participants)
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null)
            {
                TempData["ErrorMessage"] = "Open Play session was not found.";
                return RedirectToAction(nameof(MySessions));
            }

            if (session.IsArchived || session.Status == "Cancelled" || session.Status == "Completed")
            {
                var stateLabel = session.IsArchived ? "archived" : session.Status.ToLower();
                TempData["ErrorMessage"] = $"Participation cannot be updated because this session is {stateLabel}.";
                return RedirectAfterStatusUpdate(sessionId, returnTo);
            }

            var participant = session.Participants.FirstOrDefault(p => p.PlayerId == currentUserId);
            if (participant == null)
            {
                TempData["ErrorMessage"] = "You are not registered for this session.";
                return RedirectAfterStatusUpdate(sessionId, returnTo);
            }

            if (targetStatus == "Going" && participant.ParticipationStatus != "Going" && session.AvailableSlots <= 0)
            {
                TempData["ErrorMessage"] = "Cannot rejoin because all slots in this session are currently filled.";
                return RedirectAfterStatusUpdate(sessionId, returnTo);
            }

            participant.ParticipationStatus = targetStatus;
            participant.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = targetStatus == "Going"
                ? $"You are confirmed as Going for '{session.Title}'."
                : $"You have withdrawn from '{session.Title}'.";

            return RedirectAfterStatusUpdate(sessionId, returnTo);
        }

        // POST: /Participation/TogglePayment
        [HttpPost]
        [Authorize(Roles = "Organizer,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePayment(int participantId)
        {
            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(currentUserId))
            {
                return Challenge();
            }

            var participant = await _context.SessionParticipants
                .Include(p => p.Session)
                .FirstOrDefaultAsync(p => p.ParticipantId == participantId);

            if (participant == null || participant.Session == null)
            {
                return NotFound();
            }

            if (!User.IsInRole("Admin") && participant.Session.OrganizerId != currentUserId)
            {
                return Forbid();
            }

            participant.PaymentStatus = participant.PaymentStatus == "Paid" ? "Pending" : "Paid";
            participant.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Participant payment status updated to {participant.PaymentStatus}.";
            return RedirectToAction("Details", "OpenPlay", new { id = participant.SessionId });
        }

        // GET: /Participation/History
        [HttpGet]
        public async Task<IActionResult> History()
        {
            await _sessionStatusService.UpdateExpiredSessionsAsync();

            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(currentUserId))
            {
                return Challenge();
            }

            var viewModel = new HistoryViewModel();

            if (User.IsInRole("Admin"))
            {
                viewModel.CurrentRole = "Admin";
                viewModel.ShowArchivedCourts = true;

                viewModel.ArchivedSessions = await _context.OpenPlaySessions
                    .Include(s => s.Court)
                    .Include(s => s.Organizer)
                    .Include(s => s.Participants)
                    .Where(s => s.IsArchived)
                    .OrderByDescending(s => s.SessionDate)
                    .ThenByDescending(s => s.StartTime)
                    .ToListAsync();

                viewModel.ArchivedBookings = await _context.CourtBookings
                    .Include(b => b.Court)
                    .Include(b => b.RequestedByUser)
                    .Where(b => b.IsArchived)
                    .OrderByDescending(b => b.BookingDate)
                    .ToListAsync();

                viewModel.ArchivedCourts = await _context.Courts
                    .Include(c => c.Owner)
                    .Where(c => c.IsArchived)
                    .OrderByDescending(c => c.CreatedAt)
                    .ToListAsync();
            }
            else if (User.IsInRole("CourtOwner"))
            {
                viewModel.CurrentRole = "CourtOwner";
                viewModel.ShowArchivedCourts = true;

                viewModel.ArchivedSessions = await _context.OpenPlaySessions
                    .Include(s => s.Court)
                    .Include(s => s.Organizer)
                    .Include(s => s.Participants)
                    .Where(s => s.IsArchived && s.Court != null && s.Court.OwnerId == currentUserId)
                    .OrderByDescending(s => s.SessionDate)
                    .ThenByDescending(s => s.StartTime)
                    .ToListAsync();

                viewModel.ArchivedBookings = await _context.CourtBookings
                    .Include(b => b.Court)
                    .Include(b => b.RequestedByUser)
                    .Where(b => b.IsArchived && b.Court != null && b.Court.OwnerId == currentUserId)
                    .OrderByDescending(b => b.BookingDate)
                    .ToListAsync();

                viewModel.ArchivedCourts = await _context.Courts
                    .Include(c => c.Owner)
                    .Where(c => c.IsArchived && c.OwnerId == currentUserId)
                    .OrderByDescending(c => c.CreatedAt)
                    .ToListAsync();
            }
            else if (User.IsInRole("Organizer"))
            {
                viewModel.CurrentRole = "Organizer";
                viewModel.ShowArchivedCourts = false;

                viewModel.ArchivedSessions = await _context.OpenPlaySessions
                    .Include(s => s.Court)
                    .Include(s => s.Organizer)
                    .Include(s => s.Participants)
                    .Where(s => s.IsArchived && s.OrganizerId == currentUserId)
                    .OrderByDescending(s => s.SessionDate)
                    .ThenByDescending(s => s.StartTime)
                    .ToListAsync();

                viewModel.ArchivedBookings = await _context.CourtBookings
                    .Include(b => b.Court)
                    .Include(b => b.RequestedByUser)
                    .Where(b => b.IsArchived && b.RequestedByUserId == currentUserId)
                    .OrderByDescending(b => b.BookingDate)
                    .ToListAsync();
            }
            else
            {
                viewModel.CurrentRole = "Player";
                viewModel.ShowArchivedCourts = false;

                viewModel.ArchivedSessions = await _context.OpenPlaySessions
                    .Include(s => s.Court)
                    .Include(s => s.Organizer)
                    .Include(s => s.Participants)
                    .Where(s => s.IsArchived && s.Participants.Any(p => p.PlayerId == currentUserId))
                    .OrderByDescending(s => s.SessionDate)
                    .ThenByDescending(s => s.StartTime)
                    .ToListAsync();

                viewModel.ArchivedBookings = await _context.CourtBookings
                    .Include(b => b.Court)
                    .Include(b => b.RequestedByUser)
                    .Where(b => b.IsArchived && b.RequestedByUserId == currentUserId)
                    .OrderByDescending(b => b.BookingDate)
                    .ToListAsync();
            }

            return View(viewModel);
        }

        private IActionResult RedirectAfterStatusUpdate(int sessionId, string? returnTo)
        {
            if (returnTo == "Details")
            {
                return RedirectToAction("Details", "OpenPlay", new { id = sessionId });
            }

            return RedirectToAction(nameof(MySessions));
        }
    }
}
