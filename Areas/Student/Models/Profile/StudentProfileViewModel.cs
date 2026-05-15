namespace TTTA.Areas.Student.Models.Profile
{
    public class StudentProfileViewModel
    {
        public StudentProfileSummaryResponse Summary { get; set; } = new StudentProfileSummaryResponse();
        public StudentProfileDetailResponse Detail { get; set; } = new StudentProfileDetailResponse();
    }
}
