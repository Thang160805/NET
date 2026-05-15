namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceClassOptionResponse
    {
        public long Id { get; set; }
        public long CourseId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
    }
}
