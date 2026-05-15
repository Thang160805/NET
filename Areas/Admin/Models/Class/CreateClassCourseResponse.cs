using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Class
{
    public class CreateClassCourseResponse
    {
        public long CourseId { get; set; }
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public int MinStudents { get; set; }
        public int MaxStudents { get; set; }
        public List<CreateClassScheduleResponse> Schedules { get; set; } = new List<CreateClassScheduleResponse>();
        public List<CreateClassStudentResponse> RegisteredStudents { get; set; } = new List<CreateClassStudentResponse>();
    }
}
