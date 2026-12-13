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
