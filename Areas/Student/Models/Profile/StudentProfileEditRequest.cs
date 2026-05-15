using Microsoft.AspNetCore.Http;

namespace TTTA.Areas.Student.Models.Profile
{
    public class StudentProfileEditRequest
    {
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Address { get; set; } = "";
        public DateOnly? BirthDate { get; set; }
        public IFormFile? AvatarFile { get; set; }
    }
}
