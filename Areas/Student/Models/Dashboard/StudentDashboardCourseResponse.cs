namespace TTTA.Areas.Student.Models.Dashboard
{
    public class StudentDashboardCourseResponse
    {
        public long CourseId { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string Description { get; set; } = "";
        public string Level { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string ScheduleText { get; set; } = "";
        public string StartText { get; set; } = "";
        public int FillPercent { get; set; }
    }
}
