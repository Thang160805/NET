using System;

namespace TTTA.Areas.Teacher.Models.Report
{
    public class TeacherAttendanceClassResponse
    {
        public long ClassId { get; set; }
        public long CourseId { get; set; }
        public long? ClassSessionId { get; set; }
        public int SessionNumber { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string RoomName { get; set; } = "";
        public int StudentCount { get; set; }
        public DateOnly AttendanceDate { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public string TimeText { get; set; } = "";
        public string Status { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string CheckInAtText { get; set; } = "";
        public string CheckOutAtText { get; set; } = "";
        public bool AllowCheckIn { get; set; }
        public bool AllowCheckOut { get; set; }
        public string ActionHint { get; set; } = "";
    }
}
