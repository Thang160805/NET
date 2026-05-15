namespace TTTA.Areas.Student.Models.Profile
{
    public class StudentChangePasswordResponse
    {
        public long UserId { get; set; }
        public string StudentCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Username { get; set; } = "";
        public string Email { get; set; } = "";
        public string StatusText { get; set; } = "";
    }
}
