namespace TTTA.Areas.Admin.Models.Class
{
    public class ClassDetailStudentResponse
    {
        public long StudentId { get; set; }
        public string StudentCode { get; set; } = "";
        public string StudentName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Level { get; set; } = "";
        public string Status { get; set; } = "";
    }
}
