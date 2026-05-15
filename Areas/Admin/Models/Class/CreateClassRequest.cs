using System;
using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Class
{
    public class CreateClassRequest
    {
        public long? ClassId { get; set; }
        public long? CourseId { get; set; }
        public long? RoomId { get; set; }
        public string ClassName { get; set; } = "";
        public DateOnly? StartDate { get; set; }
        public List<long> SelectedCourseScheduleIds { get; set; } = new List<long>();
    }
}
