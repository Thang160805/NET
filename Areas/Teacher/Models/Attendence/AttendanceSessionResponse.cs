using System;

namespace TTTA.Areas.Teacher.Models.Attendence
{
    public class AttendanceSessionResponse
    {
        public int SessionNumber { get; set; }
        public string SessionName { get; set; } = "";
        public DateOnly StudyDate { get; set; }
        public string ScheduleText { get; set; } = "";
        public string TimeText { get; set; } = "";
        public long? ClassSessionId { get; set; }
        public bool IsAttendanceTaken { get; set; }
    }
}
