using System.Collections.Generic;

namespace TTTA.Areas.Student.Models.Schedule
{
    public class StudentScheduleDayResponse
    {
        public string DayOfWeek { get; set; } = "";
        public string DayText { get; set; } = "";
        public string DateText { get; set; } = "";
        public int DayOrder { get; set; }
        public bool IsToday { get; set; }
        public List<StudentScheduleItemResponse> Items { get; set; } = new List<StudentScheduleItemResponse>();
    }
}
