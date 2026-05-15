using System;

namespace TTTA.Areas.Student.Models.Course
{
    public class StudentCourseScheduleResponse
    {
        public long Id { get; set; }
        public long CourseId { get; set; }
        public string DayOfWeek { get; set; } = "";
        public string DayText { get; set; } = "";
        public string TimeText { get; set; } = "";
        public string ScheduleText { get; set; } = "";
        public string TeacherName { get; set; } = "";
        public string NextOccurrenceText { get; set; } = "";
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public int MinStudents { get; set; }
        public int MaxStudents { get; set; }
        public int RegisteredStudentCount { get; set; }
        public int RemainingSlots { get; set; }
        public bool IsFull { get; set; }
        public bool IsRegistered { get; set; }
        public bool IsTemporarySelection { get; set; }
        public bool CanCancelSelection { get; set; }
        public string RegistrationStatusText { get; set; } = "";
        public string RegistrationStatusClass { get; set; } = "";
    }
}
