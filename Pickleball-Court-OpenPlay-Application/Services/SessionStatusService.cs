using Microsoft.EntityFrameworkCore;
using Pickleball_Court_OpenPlay_Application.Data;

namespace Pickleball_Court_OpenPlay_Application.Services
{
    public class SessionStatusService
    {
        private readonly ApplicationDbContext _context;

        public SessionStatusService(ApplicationDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Automatically transitions active non-archived Open Play sessions whose end time has passed to Completed.
        /// Saves only when at least one session changes.
        /// </summary>
        public async Task UpdateExpiredSessionsAsync()
        {
            var now = DateTime.Now;
            var activeSessions = await _context.OpenPlaySessions
                .Where(s => !s.IsArchived && (s.Status == "Scheduled" || s.Status == "Rescheduled"))
                .ToListAsync();

            var hasChanges = false;
            foreach (var session in activeSessions)
            {
                if (session.SessionDate.Date.Add(session.EndTime) <= now)
                {
                    session.Status = "Completed";
                    hasChanges = true;
                }
            }

            if (hasChanges)
            {
                await _context.SaveChangesAsync();
            }
        }
    }
}
