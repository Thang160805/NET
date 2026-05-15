namespace TTTA.Areas.Teacher.Models.Profile
{
    public class TeacherProfileViewModel
    {
        public TeacherProfileSummaryResponse Summary { get; set; } = new TeacherProfileSummaryResponse();
        public TeacherProfileDetailResponse Detail { get; set; } = new TeacherProfileDetailResponse();
    }
}
