using System;

namespace TTTA.Areas.Teacher.Models.Profile
{
    public class TeacherProfileScheduleResponse
    {
        public long ClassId { get; set; }
        public string DayOfWeek { get; set; } = "";
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
    }
}
