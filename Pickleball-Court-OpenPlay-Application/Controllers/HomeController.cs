using System.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pickleball_Court_OpenPlay_Application.Data;
using Pickleball_Court_OpenPlay_Application.Models;
using Pickleball_Court_OpenPlay_Application.Models.ViewModels;

namespace Pickleball_Court_OpenPlay_Application.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public HomeController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var model = new DashboardViewModel
            {
                IsAuthenticated = User.Identity?.IsAuthenticated == true,
                UpcomingOpenPlay = await _context.OpenPlaySessions
                    .Include(s => s.Organizer)
                    .Include(s => s.Court)
                    .Include(s => s.Participants)
                    .Where(s => !s.IsArchived && (s.Status == "Scheduled" || s.Status == "Rescheduled"))
                    .OrderBy(s => s.SessionDate)
                    .ThenBy(s => s.StartTime)
                    .Take(6)
                    .ToListAsync(),

                FeaturedCourts = await _context.Courts
                    .Include(c => c.Owner)
                    .Where(c => !c.IsArchived && c.IsAvailable)
                    .OrderByDescending(c => c.CreatedAt)
                    .Take(4)
                    .ToListAsync()
            };

            if (!model.IsAuthenticated)
            {
                return View(model);
            }

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return View(model);
            }

            var roles = await _userManager.GetRolesAsync(currentUser);
            model.UserRole = roles.FirstOrDefault() ?? "Player";
            model.UserName = currentUser.FullName;
            model.SkillLevel = currentUser.SkillLevel;

            if (model.UserRole == "Player")
            {
                model.MyJoinedSessions = await _context.SessionParticipants
                    .Include(p => p.Session)
                        .ThenInclude(s => s!.Court)
                    .Where(p => p.PlayerId == currentUser.Id && p.ParticipationStatus == "Going" && p.Session != null && !p.Session.IsArchived)
                    .OrderBy(p => p.Session!.SessionDate)
                    .ToListAsync();

                model.MyBookings = await _context.CourtBookings
                    .Include(b => b.Court)
                    .Where(b => b.RequestedByUserId == currentUser.Id && !b.IsArchived)
                    .OrderByDescending(b => b.BookingDate)
                    .Take(5)
                    .ToListAsync();
            }
            else if (model.UserRole == "Organizer")
            {
                model.MyHostedSessions = await _context.OpenPlaySessions
                    .Include(s => s.Court)
                    .Include(s => s.Participants)
                    .Where(s => s.OrganizerId == currentUser.Id && !s.IsArchived)
                    .OrderBy(s => s.SessionDate)
                    .ToListAsync();

                model.TotalHostedPlayers = model.MyHostedSessions.Sum(s => s.GoingCount);

                model.MyBookings = await _context.CourtBookings
                    .Include(b => b.Court)
                    .Where(b => b.RequestedByUserId == currentUser.Id && !b.IsArchived)
                    .OrderByDescending(b => b.BookingDate)
                    .Take(5)
                    .ToListAsync();
            }
            else if (model.UserRole == "CourtOwner")
            {
                model.MyOwnedCourts = await _context.Courts
                    .Where(c => c.OwnerId == currentUser.Id && !c.IsArchived)
                    .OrderByDescending(c => c.CreatedAt)
                    .ToListAsync();

                model.IncomingBookingRequests = await _context.CourtBookings
                    .Include(b => b.Court)
                    .Include(b => b.RequestedByUser)
                    .Where(b => b.Court != null && b.Court.OwnerId == currentUser.Id && !b.IsArchived)
                    .OrderBy(b => b.BookingStatus != "Pending")
                    .ThenBy(b => b.BookingDate)
                    .ToListAsync();

                model.ConfirmedRevenue = model.IncomingBookingRequests
                    .Where(b => b.PaymentStatus == "Paid")
                    .Sum(b => b.TotalAmount);
            }
            else if (model.UserRole == "Admin")
            {
                model.TotalUsersCount = await _context.Users.CountAsync();
                model.TotalActiveCourtsCount = await _context.Courts.CountAsync(c => !c.IsArchived);
                model.TotalActiveSessionsCount = await _context.OpenPlaySessions.CountAsync(s => !s.IsArchived && (s.Status == "Scheduled" || s.Status == "Rescheduled"));
                model.TotalPendingBookingsCount = await _context.CourtBookings.CountAsync(b => !b.IsArchived && b.BookingStatus == "Pending");

                model.AllPlatformCourts = await _context.Courts
                    .Include(c => c.Owner)
                    .Where(c => !c.IsArchived)
                    .OrderByDescending(c => c.CreatedAt)
                    .ToListAsync();

                model.RecentUsers = await _context.Users
                    .OrderByDescending(u => u.CreatedAt)
                    .Take(8)
                    .ToListAsync();
            }

            return View(model);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
