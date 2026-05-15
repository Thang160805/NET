namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceStudentCourseFeeResponse
    {
        public long Id { get; set; }
        public string StudentName { get; set; } = "";
        public string StudentCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string TotalAmountText { get; set; } = "";
        public string PaidAmountText { get; set; } = "";
        public string RemainingAmountText { get; set; } = "";
        public string Status { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string DueDateText { get; set; } = "";
    }
}
