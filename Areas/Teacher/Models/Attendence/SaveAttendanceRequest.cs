using System;
using System.Collections.Generic;

namespace TTTA.Areas.Teacher.Models.Attendence
{
    public class SaveAttendanceRequest
    {
        public long? ClassId { get; set; }
        public int SessionNumber { get; set; }
        public DateOnly AttendanceDate { get; set; }
        public long ClassSessionId { get; set; }
        public bool IsAttendanceTaken { get; set; }
        public List<SaveAttendanceStudentRequest> Students { get; set; } = new List<SaveAttendanceStudentRequest>();
    }
}
