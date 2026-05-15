using System.Collections.Generic;
using TTTA.Areas.Admin.Models.Course;
using TTTA.Models;

namespace TTTA.Areas.Admin.Models.Schedule
{
    public class ScheduleDetailsViewModel
    {
        public List<CourseResponse> CourseOptions { get; set; } = new List<CourseResponse>();
        public long? SelectedCourseId { get; set; }
        public CourseResponse? SelectedCourse { get; set; }
        public List<CourseSchedules> ScheduleOptions { get; set; } = new List<CourseSchedules>();
        public long? SelectedScheduleId { get; set; }
        public CourseSchedules? SelectedSchedule { get; set; }
    }
}
