namespace TTTA.Areas.Student.Models.Profile
{
    public class StudentProfileDetailResponse
    {
        public long? StudentId { get; set; }
        public long UserId { get; set; }
        public string StudentCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Initials { get; set; } = "";
        public string Avatar { get; set; } = "";
        public string Username { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Address { get; set; } = "";
        public string BirthDateText { get; set; } = "";
        public string BirthDateValue { get; set; } = "";
        public string Level { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string LearningModeText { get; set; } = "";
        public string ParentFullName { get; set; } = "";
        public string ParentPhone { get; set; } = "";
        public string ParentEmail { get; set; } = "";
        public string ParentRelationship { get; set; } = "";
        public string ParentAddress { get; set; } = "";
    }
}
