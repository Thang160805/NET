using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Class
{
    public class ClassDetailViewModel
    {
        public ClassDetailResponse ClassDetail { get; set; } = new ClassDetailResponse();
        public List<ClassDetailTeacherResponse> Teachers { get; set; } = new List<ClassDetailTeacherResponse>();
        public List<ClassDetailStudentResponse> Students { get; set; } = new List<ClassDetailStudentResponse>();
        public List<ClassDetailScheduleResponse> Schedules { get; set; } = new List<ClassDetailScheduleResponse>();
    }
}
