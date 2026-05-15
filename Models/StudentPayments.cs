using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class StudentPayments
    {
        [Key]
        public long Id { get; set; }
        public long StudentCourseFeeId { get; set; }
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = "";
        public DateTime PaidAt { get; set; } = DateTime.Now;
        public string Note { get; set; } = "";
        public DateTime? CreatedAt { get; set; }

    }
}