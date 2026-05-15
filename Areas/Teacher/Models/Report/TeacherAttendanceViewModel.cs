using System.Collections.Generic;

namespace TTTA.Areas.Teacher.Models.Report
{
    public class TeacherAttendanceViewModel
    {
        public TeacherAttendanceSummaryResponse Summary { get; set; } = new TeacherAttendanceSummaryResponse();
        public List<TeacherAttendanceClassResponse> Items { get; set; } = new List<TeacherAttendanceClassResponse>();
    }
}
