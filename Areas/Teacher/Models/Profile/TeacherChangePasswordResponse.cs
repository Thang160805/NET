namespace TTTA.Areas.Teacher.Models.Profile
{
    public class TeacherChangePasswordResponse
    {
        public long TeacherId { get; set; }
        public string TeacherCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Username { get; set; } = "";
        public string Email { get; set; } = "";
        public string StatusText { get; set; } = "";
    }
}
