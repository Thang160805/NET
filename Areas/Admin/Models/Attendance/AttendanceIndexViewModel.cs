using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Attendance
{
    public class AttendanceIndexViewModel
    {
        public AttendanceFilterReponse ClassFilter { get; set; } = new AttendanceFilterReponse();
        public AttendanceFilterReponse TeacherFilter { get; set; } = new AttendanceFilterReponse();
        public AttendanceSummaryReponse Summary { get; set; } = new AttendanceSummaryReponse();
        public List<AttendanceTeacherReponse> TeacherAttendances { get; set; } = new List<AttendanceTeacherReponse>();
        public List<AttendanceClassReponse> ClassAttendances { get; set; } = new List<AttendanceClassReponse>();
        public List<AttendanceOptionReponse> TeacherOptions { get; set; } = new List<AttendanceOptionReponse>();
        public List<AttendanceOptionReponse> ClassOptions { get; set; } = new List<AttendanceOptionReponse>();
    }
}
