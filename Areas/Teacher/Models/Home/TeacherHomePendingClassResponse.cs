using System;

namespace TTTA.Areas.Teacher.Models.Home
{
    public class TeacherHomePendingClassResponse
    {
        public long ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string RoomDisplay { get; set; } = "";
        public string DayOfWeek { get; set; } = "";
        public string DayText { get; set; } = "";
        public string TimeText { get; set; } = "";
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public int StudentCount { get; set; }
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string ActionText { get; set; } = "";
        public string ActionController { get; set; } = "";
    }
}
