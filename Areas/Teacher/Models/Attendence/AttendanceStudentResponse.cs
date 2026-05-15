namespace TTTA.Areas.Teacher.Models.Attendence
{
    public class AttendanceStudentResponse
    {
        public long? AttendanceId { get; set; }
        public long StudentId { get; set; }
        public string StudentName { get; set; } = "";
        public string DefaultStatus { get; set; } = "CM";
        public string Note { get; set; } = "";
    }
}
