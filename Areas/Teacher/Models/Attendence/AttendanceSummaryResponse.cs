namespace TTTA.Areas.Teacher.Models.Attendence
{
    public class AttendanceSummaryResponse
    {
        public int TotalStudents { get; set; }
        public int PresentStudents { get; set; }
        public int LateStudents { get; set; }
        public int ExcusedStudents { get; set; }
        public int AbsentStudents { get; set; }
    }
}
