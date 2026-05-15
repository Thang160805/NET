using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceStudentPaymentHistoryViewModel
    {
        public FinanceStudentCourseFeeResponse Fee { get; set; } = new FinanceStudentCourseFeeResponse();
        public List<FinanceStudentPaymentItemResponse> Payments { get; set; } = new List<FinanceStudentPaymentItemResponse>();
    }
}
