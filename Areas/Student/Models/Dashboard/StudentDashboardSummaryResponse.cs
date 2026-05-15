namespace TTTA.Areas.Student.Models.Dashboard
{
    public class StudentDashboardSummaryResponse
    {
        public string StudentName { get; set; } = "";
        public int ActiveCourseCount { get; set; }
        public int ActiveClassCount { get; set; }
        public int TodaySessionCount { get; set; }
        public int PendingRegistrationCount { get; set; }
        public int ImportantNoticeCount { get; set; }
        public int AttendancePercent { get; set; }
        public int CourseProgressPercent { get; set; }
        public int CompletedSessionCount { get; set; }
        public int TotalSessionCount { get; set; }
        public string AttendanceText { get; set; } = "";
        public string CourseProgressText { get; set; } = "";
        public string NextSessionTime { get; set; } = "";
        public string NextSessionTitle { get; set; } = "";
        public string NextSessionMeta { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
    }
}
