using System;
using Microsoft.AspNetCore.Http;

namespace TTTA.Areas.Teacher.Models.Profile
{
    public class TeacherProfileEditRequest
    {
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Address { get; set; } = "";
        public DateOnly? BirthDate { get; set; }
        public IFormFile? AvatarFile { get; set; }
    }
}
