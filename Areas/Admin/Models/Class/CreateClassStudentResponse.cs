namespace TTTA.Areas.Admin.Models.Class
{
    public class CreateClassStudentResponse
    {
        public long StudentId { get; set; }
        public string StudentCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Status { get; set; } = "";
        public string RegisteredScheduleText { get; set; } = "";
    }
}
