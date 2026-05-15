namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceStudentTuitionRowResponse
    {
        public long StudentId { get; set; }
        public long CourseId { get; set; }
        public long? ClassId { get; set; }
        public long? StudentCourseFeeId { get; set; }
        public string StudentCode { get; set; } = "";
        public string StudentName { get; set; } = "";
        public string Phone { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string ClassName { get; set; } = "";
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingAmount { get; set; }
        public string TotalAmountText { get; set; } = "";
        public string PaidAmountText { get; set; } = "";
        public string RemainingAmountText { get; set; } = "";
        public string Status { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public int PaymentCount { get; set; }
        public string LatestPaymentText { get; set; } = "";
    }
}
