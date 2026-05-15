namespace TTTA.Areas.Student.Models.Profile
{
    public class StudentParentProfileRequest
    {
        public string ParentFullName { get; set; } = "";
        public string ParentPhone { get; set; } = "";
        public string ParentEmail { get; set; } = "";
        public string Relationship { get; set; } = "";
        public string ParentAddress { get; set; } = "";
    }
}
