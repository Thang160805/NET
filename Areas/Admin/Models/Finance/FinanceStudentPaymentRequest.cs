using System;

namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceStudentPaymentRequest
    {
        public long StudentId { get; set; }
        public long CourseId { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = "";
        public DateTime PaidAt { get; set; } = DateTime.Now;
        public DateTime? DueDate { get; set; }
        public string Note { get; set; } = "";
    }
}
