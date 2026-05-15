using System;

namespace TTTA.Areas.Teacher.Models.Attendence
{
    public class AttendanceFilterResponse
    {
        public long? ClassId { get; set; }
        public int SessionNumber { get; set; }
        public DateOnly AttendanceDate { get; set; }
    }
}
