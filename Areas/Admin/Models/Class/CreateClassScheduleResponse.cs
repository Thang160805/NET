namespace TTTA.Areas.Admin.Models.Class
{
    public class CreateClassScheduleResponse
    {
        public long Id { get; set; }
        public long? TeacherId { get; set; }
        public string TeacherName { get; set; } = "";
        public string DayOfWeek { get; set; } = "";
        public string TimeText { get; set; } = "";
        public string ScheduleText { get; set; } = "";
        public int RegisteredStudentCount { get; set; }
    }
}
