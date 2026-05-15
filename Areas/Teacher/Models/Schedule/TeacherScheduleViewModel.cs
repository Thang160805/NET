using System.Collections.Generic;

namespace TTTA.Areas.Teacher.Models.Schedule
{
    public class TeacherScheduleViewModel
    {
        public TeacherScheduleSummaryResponse Summary { get; set; } = new TeacherScheduleSummaryResponse();
        public List<TeacherScheduleItemResponse> WeeklySchedules { get; set; } = new List<TeacherScheduleItemResponse>();
        public List<TeacherScheduleItemResponse> TodaySchedules { get; set; } = new List<TeacherScheduleItemResponse>();
    }
}
