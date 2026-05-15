namespace TTTA.Areas.Teacher.Models.Attendence
{
    public class AttendanceClassResponse
    {
        public long ClassId { get; set; }
        public long CourseId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string TeacherName { get; set; } = "";
        public string ShiftSummary { get; set; } = "";
    }
}
