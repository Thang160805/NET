using System.Collections.Generic;

namespace TTTA.Areas.Student.Models.Course
{
    public class StudentCourseIndexViewModel
    {
        public StudentCourseSummaryResponse Summary { get; set; } = new StudentCourseSummaryResponse();
        public List<StudentCourseResponse> Items { get; set; } = new List<StudentCourseResponse>();
        public List<string> LevelOptions { get; set; } = new List<string>();
        public string? Search { get; set; }
        public string? Level { get; set; }
    }
}
