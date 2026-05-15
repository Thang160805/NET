using System;
using System.Collections.Generic;

namespace TTTA.Areas.Teacher.Models.Report
{
    public class TeachingReportRecord
    {
        public string Id { get; set; } = "";
        public long TeacherId { get; set; }
        public string TeacherName { get; set; } = "";
        public string TeacherEmail { get; set; } = "";
        public long ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string RoomName { get; set; } = "";
        public string ScheduleText { get; set; } = "";
        public string EvaluationType { get; set; } = "";
        public string TaughtContent { get; set; } = "";
        public string ClassEvaluation { get; set; } = "";
        public string NextPlan { get; set; } = "";
        public DateTime SubmittedAt { get; set; }
        public List<TeachingReportAttachmentRecord> Attachments { get; set; } = new List<TeachingReportAttachmentRecord>();
    }
}
