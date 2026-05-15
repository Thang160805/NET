namespace TTTA.Areas.Admin.Models.Class
{
    public class ClassDetailTeacherResponse
    {
        public long TeacherId { get; set; }
        public string TeacherName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Specialization { get; set; } = "";
        public string Status { get; set; } = "";
    }
}
