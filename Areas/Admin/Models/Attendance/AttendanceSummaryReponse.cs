namespace TTTA.Areas.Admin.Models.Attendance
{
    public class AttendanceSummaryReponse
    {
        public int TotalClasses { get; set; }
        public int SubmittedClasses { get; set; }
        public int PendingClasses { get; set; }
        public int SubmittedTeachers { get; set; }
    }
}
