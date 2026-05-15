namespace TTTA.Areas.Admin.Models.Attendance
{
    public class AttendanceTeacherReponse
    {
        public long? TeacherId { get; set; }
        public long ClassId { get; set; }
        public long? ClassSessionId { get; set; }
        public string TeacherName { get; set; } = "";
        public string? TeacherAvatar { get; set; }
        public string Specialization { get; set; } = "";
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string RoomName { get; set; } = "";
        public string RoomCode { get; set; } = "";
        public int SessionNumber { get; set; }
        public string ScheduleText { get; set; } = "";
        public string Status { get; set; } = "";
        public string CheckInAtText { get; set; } = "";
        public string CheckOutAtText { get; set; } = "";
        public string AttendanceStatusText { get; set; } = "";
    }
}
