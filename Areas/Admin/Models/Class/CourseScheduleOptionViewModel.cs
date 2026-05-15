namespace TTTA.Areas.Admin.Models.Class
{
    public class CourseScheduleOptionViewModel
    {
        public long Id { get; set; }
        public long CourseId { get; set; }
        public string CourseName { get; set; } = "";
        public string ScheduleText { get; set; } = "";
    }
}
