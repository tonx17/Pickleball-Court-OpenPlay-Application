using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pickleball_Court_OpenPlay_Application.Data;
using Pickleball_Court_OpenPlay_Application.Models;
using Pickleball_Court_OpenPlay_Application.Models.ViewModels;

namespace Pickleball_Court_OpenPlay_Application.Controllers
{
    public class OpenPlayController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public OpenPlayController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /OpenPlay (READ - Active Open Play directory with search, skill, payment, and host filters)
        [HttpGet]
        public async Task<IActionResult> Index(
            string? search,
            string? skillLevel,
            string? paymentMethod,
            bool mineOnly = false)
        {
            await SyncExpiredSessionsAsync();

            var currentUserId = _userManager.GetUserId(User);

            var query = _context.OpenPlaySessions
                .Include(s => s.Organizer)
                .Include(s => s.Court)
                .Include(s => s.Participants)
                .Where(s => !s.IsArchived)
                .AsQueryable();

            if (mineOnly && User.IsInRole("Organizer") && !string.IsNullOrEmpty(currentUserId))
            {
                query = query.Where(s => s.OrganizerId == currentUserId);
            }
            else
            {
                query = query.Where(s => s.Status == "Scheduled" || s.Status == "Rescheduled");
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(s =>
                    s.Title.ToLower().Contains(term) ||
                    (s.Court != null && (s.Court.Name.ToLower().Contains(term) || s.Court.Location.ToLower().Contains(term))) ||
                    (s.CustomVenueName != null && s.CustomVenueName.ToLower().Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(skillLevel) && skillLevel != "All")
            {
                query = query.Where(s => s.SkillLevel == skillLevel);
            }

            if (!string.IsNullOrWhiteSpace(paymentMethod) && paymentMethod != "All")
            {
                query = query.Where(s => s.AcceptedPaymentMethod == paymentMethod || s.AcceptedPaymentMethod == "Both");
            }

            ViewData["Search"] = search;
            ViewData["SkillLevel"] = skillLevel ?? "All";
            ViewData["PaymentMethod"] = paymentMethod ?? "All";
            ViewData["MineOnly"] = mineOnly;
            ViewData["CurrentUserId"] = currentUserId;

            var sessions = await query
                .OrderBy(s => s.SessionDate)
                .ThenBy(s => s.StartTime)
                .ToListAsync();

            return View(sessions);
        }

        // GET: /OpenPlay/Details/5 (READ - Session details, slot counter, and registered player roster)
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            await SyncExpiredSessionsAsync();

            var session = await _context.OpenPlaySessions
                .Include(s => s.Organizer)
                .Include(s => s.Court)
                .Include(s => s.Participants)
                    .ThenInclude(p => p.Player)
                .FirstOrDefaultAsync(s => s.SessionId == id);

            if (session == null)
            {
                return NotFound();
            }

            ViewData["CurrentUserId"] = _userManager.GetUserId(User);
            return View(session);
        }

        // GET: /OpenPlay/Create (CREATE - Organizer only)
        [Authorize(Roles = "Organizer")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var model = new OpenPlayFormViewModel
            {
                AvailableCourts = await GetActiveCourtsAsync()
            };
            return View(model);
        }

        // POST: /OpenPlay/Create
        [Authorize(Roles = "Organizer")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(OpenPlayFormViewModel model)
        {
            if (!model.CourtId.HasValue && string.IsNullOrWhiteSpace(model.CustomVenueName))
            {
                ModelState.AddModelError(nameof(model.CustomVenueName),
                    "Please select a registered court or enter a custom venue location.");
            }

            if (model.SessionDate.Date < DateTime.Today)
            {
                ModelState.AddModelError(nameof(model.SessionDate), "Session date cannot be in the past.");
            }

            if (model.EndTime <= model.StartTime)
            {
                ModelState.AddModelError(nameof(model.EndTime), "End time must be later than start time.");
            }

            if (!ModelState.IsValid)
            {
                model.AvailableCourts = await GetActiveCourtsAsync();
                return View(model);
            }

            var organizerId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(organizerId))
            {
                return Challenge();
            }

            var session = new OpenPlaySession
            {
                OrganizerId = organizerId,
                CourtId = model.CourtId,
                CustomVenueName = model.CourtId.HasValue ? null : model.CustomVenueName?.Trim(),
                Title = model.Title.Trim(),
                SessionDate = model.SessionDate.Date,
                StartTime = model.StartTime,
                EndTime = model.EndTime,
                MaxSlots = model.MaxSlots,
                SkillLevel = model.SkillLevel,
                ParticipationFee = model.ParticipationFee,
                AcceptedPaymentMethod = model.AcceptedPaymentMethod,
                Notes = model.Notes?.Trim(),
                Status = "Scheduled",
                IsArchived = false,
                CreatedAt = DateTime.Now
            };

            _context.OpenPlaySessions.Add(session);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Open Play session '{session.Title}' has been published!";
            return RedirectToAction(nameof(Details), new { id = session.SessionId });
        }

        // GET: /OpenPlay/Edit/5 (UPDATE - Organizer for own sessions, Admin for any)
        [Authorize(Roles = "Organizer,Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var session = await _context.OpenPlaySessions
                .Include(s => s.Participants)
                .FirstOrDefaultAsync(s => s.SessionId == id && !s.IsArchived);

            if (session == null)
            {
                return NotFound();
            }

            if (!CanManageSession(session))
            {
                return Forbid();
            }

            var model = new OpenPlayFormViewModel
            {
                SessionId = session.SessionId,
                Title = session.Title,
                CourtId = session.CourtId,
                CustomVenueName = session.CustomVenueName,
                SessionDate = session.SessionDate,
                StartTime = session.StartTime,
                EndTime = session.EndTime,
                MaxSlots = session.MaxSlots,
                SkillLevel = session.SkillLevel,
                ParticipationFee = session.ParticipationFee,
                AcceptedPaymentMethod = session.AcceptedPaymentMethod,
                Notes = session.Notes,
                Status = session.Status,
                AvailableCourts = await GetActiveCourtsAsync()
            };

            return View(model);
        }

        // POST: /OpenPlay/Edit/5
        [Authorize(Roles = "Organizer,Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, OpenPlayFormViewModel model)
        {
            if (id != model.SessionId)
            {
                return BadRequest();
            }

            var session = await _context.OpenPlaySessions
                .Include(s => s.Participants)
                .FirstOrDefaultAsync(s => s.SessionId == id && !s.IsArchived);

            if (session == null)
            {
                return NotFound();
            }

            if (!CanManageSession(session))
            {
                return Forbid();
            }

            if (!model.CourtId.HasValue && string.IsNullOrWhiteSpace(model.CustomVenueName))
            {
                ModelState.AddModelError(nameof(model.CustomVenueName),
                    "Please select a registered court or enter a custom venue location.");
            }

            if (model.EndTime <= model.StartTime)
            {
                ModelState.AddModelError(nameof(model.EndTime), "End time must be later than start time.");
            }

            if (model.MaxSlots < session.GoingCount)
            {
                ModelState.AddModelError(nameof(model.MaxSlots),
                    $"Maximum slots cannot be less than the {session.GoingCount} players already confirmed as Going.");
            }

            var allowedStatuses = new[] { "Scheduled", "Rescheduled", "Cancelled", "Completed" };
            if (!allowedStatuses.Contains(model.Status))
            {
                ModelState.AddModelError(nameof(model.Status), "Invalid session status selected.");
            }

            if (!ModelState.IsValid)
            {
                model.AvailableCourts = await GetActiveCourtsAsync();
                return View(model);
            }

            session.Title = model.Title.Trim();
            session.CourtId = model.CourtId;
            session.CustomVenueName = model.CourtId.HasValue ? null : model.CustomVenueName?.Trim();
            session.SessionDate = model.SessionDate.Date;
            session.StartTime = model.StartTime;
            session.EndTime = model.EndTime;
            session.MaxSlots = model.MaxSlots;
            session.SkillLevel = model.SkillLevel;
            session.ParticipationFee = model.ParticipationFee;
            session.AcceptedPaymentMethod = model.AcceptedPaymentMethod;
            session.Notes = model.Notes?.Trim();
            session.Status = model.Status;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Session '{session.Title}' updated successfully.";
            return RedirectToAction(nameof(Details), new { id = session.SessionId });
        }

        // POST: /OpenPlay/UpdateStatus/5 (UPDATE - Quick lifecycle status transition on Details page)
        [Authorize(Roles = "Organizer,Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            var session = await _context.OpenPlaySessions
                .FirstOrDefaultAsync(s => s.SessionId == id && !s.IsArchived);

            if (session == null)
            {
                return NotFound();
            }

            if (!CanManageSession(session))
            {
                return Forbid();
            }

            var allowedStatuses = new[] { "Scheduled", "Rescheduled", "Cancelled", "Completed" };
            if (!allowedStatuses.Contains(status))
            {
                return BadRequest();
            }

            session.Status = status;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Session status changed to {status}.";
            return RedirectToAction(nameof(Details), new { id = session.SessionId });
        }

        // POST: /OpenPlay/Archive/5 (DELETE / SOFT-ARCHIVE - Moves Completed/Cancelled sessions to History)
        [Authorize(Roles = "Organizer,Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Archive(int id)
        {
            var session = await _context.OpenPlaySessions
                .FirstOrDefaultAsync(s => s.SessionId == id && !s.IsArchived);

            if (session == null)
            {
                return NotFound();
            }

            if (!CanManageSession(session))
            {
                return Forbid();
            }

            if (session.Status != "Completed" && session.Status != "Cancelled")
            {
                TempData["ErrorMessage"] = "Mark the session as Completed or Cancelled before archiving it.";
                return RedirectToAction(nameof(Details), new { id = session.SessionId });
            }

            session.IsArchived = true;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Session '{session.Title}' has been archived to History.";
            return RedirectToAction(nameof(Index));
        }

        private bool CanManageSession(OpenPlaySession session)
        {
            if (User.IsInRole("Admin"))
            {
                return true;
            }

            var currentUserId = _userManager.GetUserId(User);
            return User.IsInRole("Organizer") && session.OrganizerId == currentUserId;
        }

        private async Task<List<Court>> GetActiveCourtsAsync()
        {
            return await _context.Courts
                .Where(c => !c.IsArchived && c.IsAvailable)
                .OrderBy(c => c.Name)
                .ToListAsync();
        }

        private async Task SyncExpiredSessionsAsync()
        {
            var now = DateTime.Now;
            var activeSessions = await _context.OpenPlaySessions
                .Where(s => !s.IsArchived && (s.Status == "Scheduled" || s.Status == "Rescheduled"))
                .ToListAsync();

            var changed = false;
            foreach (var s in activeSessions)
            {
                if (s.SessionDate.Date.Add(s.EndTime) <= now)
                {
                    s.Status = "Completed";
                    changed = true;
                }
            }

            if (changed)
            {
                await _context.SaveChangesAsync();
            }
        }
    }
}
