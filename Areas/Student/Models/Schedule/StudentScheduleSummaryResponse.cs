namespace TTTA.Areas.Student.Models.Schedule
{
    public class StudentScheduleSummaryResponse
    {
        public string StudentName { get; set; } = "";
        public int TotalSessions { get; set; }
        public int TotalClasses { get; set; }
        public int TotalRooms { get; set; }
        public int PendingRegistrations { get; set; }
        public string NearestSessionTime { get; set; } = "";
        public string NearestSessionClassName { get; set; } = "";
        public string NearestSessionDayText { get; set; } = "";
        public string RoomSummary { get; set; } = "";
        public string WeekDayRangeText { get; set; } = "";
        public string WeekRangeText { get; set; } = "";
    }
}
