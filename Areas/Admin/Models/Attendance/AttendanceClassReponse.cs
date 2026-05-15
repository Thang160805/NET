using System;

namespace TTTA.Areas.Admin.Models.Attendance
{
    public class AttendanceClassReponse
    {
        public long ClassId { get; set; }
        public long CourseId { get; set; }
        public long? ClassSessionId { get; set; }
        public long? TeacherId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string TeacherName { get; set; } = "";
        public string? TeacherAvatar { get; set; }
        public string TeacherSpecialization { get; set; } = "";
        public string RoomName { get; set; } = "";
        public string RoomCode { get; set; } = "";
        public int SessionNumber { get; set; }
        public string ScheduleText { get; set; } = "";
        public string MarkedAtText { get; set; } = "";
        public string Status { get; set; } = "";
        public int TotalStudents { get; set; }
        public int AttendanceCount { get; set; }
        public int PresentStudents { get; set; }
        public int LateStudents { get; set; }
        public int ExcusedStudents { get; set; }
        public int AbsentStudents { get; set; }
        public string SummaryText { get; set; } = "";
        public TimeOnly? SortStartTime { get; set; }
    }
}
