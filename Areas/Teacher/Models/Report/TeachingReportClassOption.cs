namespace TTTA.Areas.Teacher.Models.Report
{
    public class TeachingReportClassOption
    {
        public long ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string RoomName { get; set; } = "";
        public string ScheduleText { get; set; } = "";
        public string DisplayName => string.IsNullOrWhiteSpace(CourseCode)
            ? ClassName
            : ClassName + " (" + CourseCode + ")";
    }
}
