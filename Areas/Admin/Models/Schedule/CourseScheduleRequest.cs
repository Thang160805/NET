namespace TTTA.Areas.Admin.Models.Course
{
    public class CourseScheduleRequest
    {
        public long CourseId { get; set; }
        public long? TeacherId { get; set; }
        public string DayOfWeek { get; set; } = "";
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
    }
}
