using System;

namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceStudentPaymentItemResponse
    {
        public long Id { get; set; }
        public long StudentCourseFeeId { get; set; }
        public decimal Amount { get; set; }
        public string AmountText { get; set; } = "";
        public string PaymentMethod { get; set; } = "";
        public DateTime PaidAt { get; set; }
        public string PaidAtText { get; set; } = "";
        public string Note { get; set; } = "";
    }
}
