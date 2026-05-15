namespace TTTA.Areas.Teacher.Models.Profile
{
    public class TeacherProfileClassResponse
    {
        public long ClassId { get; set; }
        public long CourseId { get; set; }
        public string CourseName { get; set; } = "";
        public string LevelName { get; set; } = "";
        public string Status { get; set; } = "";
    }
}
