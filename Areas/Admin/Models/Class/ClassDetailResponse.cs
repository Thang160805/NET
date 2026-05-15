using System;

namespace TTTA.Areas.Admin.Models.Class
{
    public class ClassDetailResponse
    {
        public long Id { get; set; }
        public long CourseId { get; set; }
        public long ScheduleGroupId { get; set; }
        public long TeacherId { get; set; }
        public long RoomId { get; set; }
        public string ClassName { get; set; } = "";
        public DateOnly StartDate { get; set; }
        public string Status { get; set; } = "";
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string CourseLevel { get; set; } = "";
        public int CourseDuration { get; set; }
        public int MinStudents { get; set; }
        public int MaxStudents { get; set; }

        public string RoomName { get; set; } = "";
        public string RoomCode { get; set; } = "";
        public string RoomLocation { get; set; } = "";
        public int RoomCapacity { get; set; }
        public bool RoomStatus { get; set; }
    }
}
