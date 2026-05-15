using System.Collections.Generic;

namespace TTTA.Areas.Student.Models.RegistrationCourse
{
    public class RegistrationCourseResponse
    {
        public RegistrationCourseRequest Request { get; set; } = new RegistrationCourseRequest();
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseLevel { get; set; } = "";
        public string ScheduleText { get; set; } = "";
        public string TeacherName { get; set; } = "";
        public string DayText { get; set; } = "";
        public string TimeText { get; set; } = "";
        public string NextOccurrenceText { get; set; } = "";
        public string StudentName { get; set; } = "";
        public string StudentEmail { get; set; } = "";
        public string StudentPhone { get; set; } = "";
        public bool HasStudentProfile { get; set; }
        public bool HasCurrentSelection { get; set; }
        public string CurrentSelectionText { get; set; } = "";
        public int SelectedStudentCount { get; set; }
        public int RemainingSlots { get; set; }
        public int MaxStudents { get; set; }
        public int MinStudents { get; set; }
        public List<string> LevelOptions { get; set; } = new List<string>
        {
            "Beginner",
            "Elementary",
            "Intermediate",
            "Advanced"
        };
    }
}
