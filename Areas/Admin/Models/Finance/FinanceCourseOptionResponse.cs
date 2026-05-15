namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceCourseOptionResponse
    {
        public long StudentId { get; set; }
        public long Id { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public decimal Price { get; set; }
        public string PriceText { get; set; } = "";
    }
}
