using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceStudentPaymentViewModel
    {
        public FinanceStudentPaymentRequest Request { get; set; } = new FinanceStudentPaymentRequest();
        public List<FinanceStudentOptionResponse> StudentOptions { get; set; } = new List<FinanceStudentOptionResponse>();
        public List<FinanceCourseOptionResponse> CourseOptions { get; set; } = new List<FinanceCourseOptionResponse>();
        public List<FinanceStudentCourseFeeResponse> RecentFees { get; set; } = new List<FinanceStudentCourseFeeResponse>();
    }
}
