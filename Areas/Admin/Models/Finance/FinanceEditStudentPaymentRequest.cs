using System;

namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceEditStudentPaymentRequest
    {
        public long Id { get; set; }
        public long StudentCourseFeeId { get; set; }
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = "";
        public DateTime PaidAt { get; set; } = DateTime.Now;
        public string Note { get; set; } = "";
    }
}
