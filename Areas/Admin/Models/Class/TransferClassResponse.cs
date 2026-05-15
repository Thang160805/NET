namespace TTTA.Areas.Admin.Models.Class
{
    public class TransferClassResponse
    {
        public long ClassId { get; set; }
        public long CourseId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string TeacherName { get; set; } = "";
        public string ScheduleSummary { get; set; } = "";
        public int CurrentStudentCount { get; set; }
        public int MaxStudents { get; set; }
    }
}
