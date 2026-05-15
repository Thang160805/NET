using System;

namespace TTTA.Areas.Student.Models.Schedule
{
    public class StudentScheduleItemResponse
    {
        public long ClassId { get; set; }
        public long CourseId { get; set; }
        public long ScheduleGroupId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string DayOfWeek { get; set; } = "";
        public string DayText { get; set; } = "";
        public int DayOrder { get; set; }
        public DateOnly StudyDate { get; set; }
        public string StudyDateText { get; set; } = "";
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public DateTime StartDateTime { get; set; }
        public DateTime EndDateTime { get; set; }
        public string TimeText { get; set; } = "";
        public string ScheduleText { get; set; } = "";
        public long RoomId { get; set; }
        public string RoomName { get; set; } = "";
        public string RoomCode { get; set; } = "";
        public string RoomText { get; set; } = "";
        public string TeacherName { get; set; } = "";
        public string NoteText { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string CardClass { get; set; } = "";
        public string AccentClass { get; set; } = "";
        public bool IsPendingRegistration { get; set; }
    }
}
