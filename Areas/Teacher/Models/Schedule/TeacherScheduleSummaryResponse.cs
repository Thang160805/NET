namespace TTTA.Areas.Teacher.Models.Schedule
{
    public class TeacherScheduleSummaryResponse
    {
        public string TeacherName { get; set; } = "";
        public int TotalSessions { get; set; }
        public int TotalClasses { get; set; }
        public int TotalRooms { get; set; }
        public string RoomSummary { get; set; } = "";
        public string NearestSessionTime { get; set; } = "";
        public string NearestSessionClassName { get; set; } = "";
        public string NearestSessionDayText { get; set; } = "";
    }
}
