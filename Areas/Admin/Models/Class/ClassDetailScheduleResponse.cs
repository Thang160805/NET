using System;

namespace TTTA.Areas.Admin.Models.Class
{
    public class ClassDetailScheduleResponse
    {
        public long CourseScheduleId { get; set; }
        public long? TeacherId { get; set; }
        public string TeacherName { get; set; } = "";
        public string DayOfWeek { get; set; } = "";
        public string ScheduleText { get; set; } = "";
        public string TimeText { get; set; } = "";
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
    }
}
