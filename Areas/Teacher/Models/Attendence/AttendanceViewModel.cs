using System.Collections.Generic;

namespace TTTA.Areas.Teacher.Models.Attendence
{
    public class AttendanceViewModel
    {
        public AttendanceFilterResponse Filter { get; set; } = new AttendanceFilterResponse();
        public AttendanceSelectedClassResponse SelectedClass { get; set; } = new AttendanceSelectedClassResponse();
        public List<AttendanceClassResponse> Classes { get; set; } = new List<AttendanceClassResponse>();
        public List<AttendanceSessionResponse> Sessions { get; set; } = new List<AttendanceSessionResponse>();
        public List<AttendanceStudentResponse> Students { get; set; } = new List<AttendanceStudentResponse>();
        public AttendanceSummaryResponse Summary { get; set; } = new AttendanceSummaryResponse();
    }
}
