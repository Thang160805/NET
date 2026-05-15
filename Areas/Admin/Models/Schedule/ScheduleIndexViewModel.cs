using System;
using System.Collections.Generic;
using System.Linq;
using TTTA.Areas.Admin.Models.Course;
using TTTA.Models;

namespace TTTA.Areas.Admin.Models.Schedule
{
    public class ScheduleIndexViewModel
    {
        public List<CourseResponse> CourseOptions { get; set; } = new List<CourseResponse>();
        public long? SelectedCourseId { get; set; }
        public CourseResponse? SelectedCourse { get; set; }
        public List<CourseSchedules> ScheduleItems { get; set; } = new List<CourseSchedules>();
        public long? SelectedScheduleId { get; set; }
        public CourseSchedules? SelectedSchedule { get; set; }

        public int DistinctDayCount => ScheduleItems
            .Select(item => ScheduleUiHelper.NormalizeDayOfWeek(item.DayOfWeek))
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct()
            .Count();

        public DateTime? LatestUpdatedAt => ScheduleItems
            .Select(item => item.UpdatedAt ?? item.CreatedAt)
            .Where(item => item.HasValue)
            .OrderByDescending(item => item)
            .FirstOrDefault();
    }
}
