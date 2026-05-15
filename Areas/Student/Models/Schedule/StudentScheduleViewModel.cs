using System;
using System.Collections.Generic;

namespace TTTA.Areas.Student.Models.Schedule
{
    public class StudentScheduleViewModel
    {
        public StudentScheduleSummaryResponse Summary { get; set; } = new StudentScheduleSummaryResponse();
        public List<StudentScheduleDayResponse> WeekDays { get; set; } = new List<StudentScheduleDayResponse>();
        public List<StudentScheduleItemResponse> WeeklySchedules { get; set; } = new List<StudentScheduleItemResponse>();
        public List<StudentScheduleItemResponse> TodaySchedules { get; set; } = new List<StudentScheduleItemResponse>();
        public StudentScheduleItemResponse? NextSchedule { get; set; }
        public int WeekOffset { get; set; }
        public DateOnly WeekStartDate { get; set; }
        public DateOnly WeekEndDate { get; set; }
        public string WeekRangeText { get; set; } = "";
        public bool HasStudentProfile { get; set; }
    }
}
