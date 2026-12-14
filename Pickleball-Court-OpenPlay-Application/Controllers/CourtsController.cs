using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pickleball_Court_OpenPlay_Application.Data;
using Pickleball_Court_OpenPlay_Application.Models;

namespace Pickleball_Court_OpenPlay_Application.Controllers
{
    public class CourtsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public CourtsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }
        // GET: /Courts (READ - Public court directory with search, type filter, and owner toggle)
        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? courtType, bool mineOnly = false)
        {
            var currentUserId = _userManager.GetUserId(User);

            var query = _context.Courts
                .Include(c => c.Owner)
                .Where(c => !c.IsArchived)
                .AsQueryable();

            if (mineOnly && User.IsInRole("CourtOwner") && !string.IsNullOrEmpty(currentUserId))
            {
                query = query.Where(c => c.OwnerId == currentUserId);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(c =>
                    c.Name.ToLower().Contains(term) ||
                    c.Location.ToLower().Contains(term));
            }
            if (!string.IsNullOrWhiteSpace(courtType) && courtType != "All")
            {
                query = query.Where(c => c.CourtType == courtType);
            }

            ViewData["Search"] = search;
            ViewData["CourtType"] = courtType ?? "All";
            ViewData["MineOnly"] = mineOnly;
            ViewData["CurrentUserId"] = currentUserId;

            var courts = await query
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            return View(courts);
        }
        // GET: /Courts/Details/5 (READ - Court details and upcoming reserved time slots)
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var court = await _context.Courts
                .Include(c => c.Owner)
                .Include(c => c.CourtBookings.Where(b =>
                    !b.IsArchived &&
                    b.BookingDate >= DateTime.Today &&
                    (b.BookingStatus == "Approved" || b.BookingStatus == "Pending")))
                .FirstOrDefaultAsync(c => c.CourtId == id && !c.IsArchived);

            if (court == null)
            {
                return NotFound();
            }

            ViewData["CurrentUserId"] = _userManager.GetUserId(User);
            return View(court);
        }
        // GET: /Courts/Create (CREATE - CourtOwner only)
        [Authorize(Roles = "CourtOwner")]
        [HttpGet]
        public IActionResult Create()
        {
            return View(new Court());
        }

        // POST: /Courts/Create
        [Authorize(Roles = "CourtOwner")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Court court)
        {
            if (court.CloseTime <= court.OpenTime)
            {
                ModelState.AddModelError("CloseTime", "Closing time must be later than opening time.");
            }

            // OwnerId is populated from the authenticated Identity user, not the form
            ModelState.Remove(nameof(Court.OwnerId));
            if (!ModelState.IsValid)
            {
                return View(court);
            }

            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(currentUserId))
            {
                return Challenge();
            }

            court.OwnerId = currentUserId;
            court.Name = court.Name.Trim();
            court.Location = court.Location.Trim();
            court.Description = court.Description?.Trim();
            court.CreatedAt = DateTime.Now;
            court.IsArchived = false;

            _context.Courts.Add(court);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Court '{court.Name}' has been published!";
            return RedirectToAction(nameof(Index));
        }
        // GET: /Courts/Edit/5 (UPDATE - CourtOwner for own courts, Admin for any court)
        [Authorize(Roles = "CourtOwner,Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var court = await _context.Courts
                .FirstOrDefaultAsync(c => c.CourtId == id && !c.IsArchived);

            if (court == null)
            {
                return NotFound();
            }

            if (!CanManageCourt(court))
            {
                return Forbid();
            }

            return View(court);
        }
        // POST: /Courts/Edit/5
        [Authorize(Roles = "CourtOwner,Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Court updatedCourt)
        {
            if (id != updatedCourt.CourtId)
            {
                return BadRequest();
            }

            var existingCourt = await _context.Courts
                .FirstOrDefaultAsync(c => c.CourtId == id && !c.IsArchived);

            if (existingCourt == null)
            {
                return NotFound();
            }

            if (!CanManageCourt(existingCourt))
            {
                return Forbid();
            }
            if (updatedCourt.CloseTime <= updatedCourt.OpenTime)
            {
                ModelState.AddModelError("CloseTime", "Closing time must be later than opening time.");
            }

            ModelState.Remove(nameof(Court.OwnerId));

            if (!ModelState.IsValid)
            {
                return View(updatedCourt);
            }

            existingCourt.Name = updatedCourt.Name.Trim();
            existingCourt.Location = updatedCourt.Location.Trim();
            existingCourt.CourtType = updatedCourt.CourtType;
            existingCourt.HourlyRate = updatedCourt.HourlyRate;
            existingCourt.OpenTime = updatedCourt.OpenTime;
            existingCourt.CloseTime = updatedCourt.CloseTime;
            existingCourt.AcceptedPaymentMethod = updatedCourt.AcceptedPaymentMethod;
            existingCourt.Description = updatedCourt.Description?.Trim();
            existingCourt.IsAvailable = updatedCourt.IsAvailable;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Court '{existingCourt.Name}' updated successfully.";
            return RedirectToAction(nameof(Index));
        }
        // POST: /Courts/Archive/5 (DELETE / SOFT-ARCHIVE - CourtOwner & Admin)
        [Authorize(Roles = "CourtOwner,Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Archive(int id)
        {
            var court = await _context.Courts
                .FirstOrDefaultAsync(c => c.CourtId == id && !c.IsArchived);

            if (court == null)
            {
                return NotFound();
            }

            if (!CanManageCourt(court))
            {
                return Forbid();
            }

            court.IsArchived = true;
            court.IsAvailable = false;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Court '{court.Name}' has been archived and moved to History.";
            return RedirectToAction(nameof(Index));
        }

        private bool CanManageCourt(Court court)
        {
            if (User.IsInRole("Admin"))
            {
                return true;
            }

            var currentUserId = _userManager.GetUserId(User);
            return User.IsInRole("CourtOwner") && court.OwnerId == currentUserId;
        }
    }
}
