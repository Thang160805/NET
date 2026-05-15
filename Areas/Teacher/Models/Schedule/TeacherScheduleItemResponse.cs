using System;

namespace TTTA.Areas.Teacher.Models.Schedule
{
    public class TeacherScheduleItemResponse
    {
        public long ClassId { get; set; }
        public long CourseId { get; set; }
        public long RoomId { get; set; }
        public long CourseScheduleId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string DayOfWeek { get; set; } = "";
        public string DayText { get; set; } = "";
        public string TimeText { get; set; } = "";
        public string ScheduleText { get; set; } = "";
        public string RoomName { get; set; } = "";
        public string RoomCode { get; set; } = "";
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string ActionText { get; set; } = "";
    }
}
