namespace TTTA.Areas.Teacher.Models.Home
{
    public class TeacherHomeSummaryResponse
    {
        public string TeacherName { get; set; } = "";
        public int TotalTodayClasses { get; set; }
        public int MorningClasses { get; set; }
        public int AfternoonClasses { get; set; }
        public int EveningClasses { get; set; }
        public int ExpectedStudents { get; set; }
        public string AttendanceDoneText { get; set; } = "";
        public int RemainingAttendance { get; set; }
        public int PendingTasks { get; set; }
    }
}
