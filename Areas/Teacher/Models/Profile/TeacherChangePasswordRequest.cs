namespace TTTA.Areas.Teacher.Models.Profile
{
    public class TeacherChangePasswordRequest
    {
        public string CurrentPassword { get; set; } = "";
        public string NewPassword { get; set; } = "";
        public string ConfirmPassword { get; set; } = "";
    }
}
