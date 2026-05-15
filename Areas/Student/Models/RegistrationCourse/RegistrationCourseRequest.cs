namespace TTTA.Areas.Student.Models.RegistrationCourse
{
    public class RegistrationCourseRequest
    {
        public long CourseId { get; set; }
        public long CourseScheduleId { get; set; }
        public string Level { get; set; } = "Beginner";
        public string ParentFullName { get; set; } = "";
        public string ParentPhone { get; set; } = "";
        public string ParentEmail { get; set; } = "";
        public string Relationship { get; set; } = "";
        public string ParentAddress { get; set; } = "";
    }
}
