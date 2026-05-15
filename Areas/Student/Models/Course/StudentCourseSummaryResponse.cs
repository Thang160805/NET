namespace TTTA.Areas.Student.Models.Course
{
    public class StudentCourseSummaryResponse
    {
        public int TotalCourses { get; set; }
        public int TotalSchedules { get; set; }
        public int RegisteredCourses { get; set; }
        public string NearestScheduleText { get; set; } = "";
    }
}
