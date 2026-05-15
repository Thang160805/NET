namespace TTTA.Areas.Teacher.Models.Attendence
{
    public class SaveAttendanceStudentRequest
    {
        public long? AttendanceId { get; set; }
        public long StudentId { get; set; }
        public string Status { get; set; } = "CM";
        public string Note { get; set; } = "";
    }
}
