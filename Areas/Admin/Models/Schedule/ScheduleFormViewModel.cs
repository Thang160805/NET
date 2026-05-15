using System.Collections.Generic;
using TTTA.Areas.Admin.Models.Course;
using TTTA.Models;

namespace TTTA.Areas.Admin.Models.Schedule
{
    public class ScheduleFormViewModel
    {
        public long? ScheduleId { get; set; }
        public long? SelectedCourseId { get; set; }
        public CourseResponse? SelectedCourse { get; set; }
        public List<CourseResponse> CourseOptions { get; set; } = new List<CourseResponse>();
        public List<ScheduleTeacherResponse> TeacherOptions { get; set; } = new List<ScheduleTeacherResponse>();
        public List<CourseSchedules> ScheduleOptions { get; set; } = new List<CourseSchedules>();
        public CourseScheduleRequest Request { get; set; } = new CourseScheduleRequest();
    }
}
