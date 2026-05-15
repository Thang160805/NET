namespace TTTA.Areas.Teacher.Models.Profile
{
    public class TeacherProfileDetailResponse
    {
        public long TeacherId { get; set; }
        public string TeacherCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Initials { get; set; } = "";
        public string Avatar { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Address { get; set; } = "";
        public string Username { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string Specialization { get; set; } = "";
        public string JoinDateText { get; set; } = "";
        public string BirthDateText { get; set; } = "";
        public string HourlyRateText { get; set; } = "";
        public string ClassLevelSummary { get; set; } = "";
        public string ClassNameSummary { get; set; } = "";
        public string MainShiftName { get; set; } = "";
        public string MainShiftTime { get; set; } = "";
    }
}
