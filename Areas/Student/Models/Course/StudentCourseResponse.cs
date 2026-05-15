using System.Collections.Generic;

namespace TTTA.Areas.Student.Models.Course
{
    public class StudentCourseResponse
    {
        public long Id { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string Description { get; set; } = "";
        public string Level { get; set; } = "";
        public int Duration { get; set; }
        public decimal Price { get; set; }
        public int MaxStudents { get; set; }
        public int MinStudents { get; set; }
        public string Status { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public int TotalScheduleCount { get; set; }
        public string ScheduleSummary { get; set; } = "";
        public bool IsRegistered { get; set; }
        public string RegistrationText { get; set; } = "";
        public List<StudentCourseScheduleResponse> Schedules { get; set; } = new List<StudentCourseScheduleResponse>();
    }
}
