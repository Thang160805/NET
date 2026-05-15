using System;

namespace TTTA.Areas.Admin.Models.Attendance
{
    public class AttendanceFilterReponse
    {
        public string? Search { get; set; }
        public long? TeacherId { get; set; }
        public long? ClassId { get; set; }
        public string? Status { get; set; }
        public DateOnly AttendanceDate { get; set; }
    }
}
