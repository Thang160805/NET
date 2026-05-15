namespace TTTA.Areas.Teacher.Models.Report
{
    public class TeacherAttendanceSummaryResponse
    {
        public string WorkingDateText { get; set; } = "";
        public string CurrentTimeText { get; set; } = "";
        public int TotalClasses { get; set; }
        public int CheckedInClasses { get; set; }
        public int CheckedOutClasses { get; set; }
        public string OverallStatusText { get; set; } = "";
        public string OverallStatusNote { get; set; } = "";
    }
}
