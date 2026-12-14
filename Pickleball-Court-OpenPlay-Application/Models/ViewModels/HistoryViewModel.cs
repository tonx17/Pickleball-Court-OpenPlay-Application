namespace Pickleball_Court_OpenPlay_Application.Models.ViewModels
{
    public class HistoryViewModel
    {
        public string CurrentRole { get; set; } = string.Empty;
        public bool ShowArchivedCourts { get; set; }
        public List<OpenPlaySession> ArchivedSessions { get; set; } = new();
        public List<CourtBooking> ArchivedBookings { get; set; } = new();
        public List<Court> ArchivedCourts { get; set; } = new();
    }
}
