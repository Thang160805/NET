namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceEditStudentPaymentViewModel
    {
        public FinanceStudentCourseFeeResponse Fee { get; set; } = new FinanceStudentCourseFeeResponse();
        public FinanceEditStudentPaymentRequest Request { get; set; } = new FinanceEditStudentPaymentRequest();
    }
}
