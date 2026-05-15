using System;

namespace TTTA.Areas.Teacher.Models.Report
{
    public class TeacherAttendanceActionRequest
    {
        public long ClassId { get; set; }
        public DateOnly AttendanceDate { get; set; }
        public string ActionType { get; set; } = "";
    }
}
