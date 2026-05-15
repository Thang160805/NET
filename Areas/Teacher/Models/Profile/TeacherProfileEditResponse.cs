namespace TTTA.Areas.Teacher.Models.Profile
{
    public class TeacherProfileEditResponse
    {
        public long TeacherId { get; set; }
        public string TeacherCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Address { get; set; } = "";
        public string BirthDateValue { get; set; } = "";
        public string Avatar { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string Specialization { get; set; } = "";
        public string MainShiftTime { get; set; } = "";
    }
}
