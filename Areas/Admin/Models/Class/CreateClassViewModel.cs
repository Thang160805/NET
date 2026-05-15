using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Class
{
    public class CreateClassViewModel
    {
        public CreateClassRequest Request { get; set; } = new CreateClassRequest();
        public List<CreateClassCourseResponse> CourseOptions { get; set; } = new List<CreateClassCourseResponse>();
        public List<CreateClassRoomResponse> RoomOptions { get; set; } = new List<CreateClassRoomResponse>();
    }
}
