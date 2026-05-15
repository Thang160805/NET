namespace TTTA.Areas.Teacher.Models.Attendence
{
    public class AttendanceSelectedClassResponse
    {
        public long ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string TeacherName { get; set; } = "";
        public string ScheduleText { get; set; } = "";
        public string SessionName { get; set; } = "";
    }
}
