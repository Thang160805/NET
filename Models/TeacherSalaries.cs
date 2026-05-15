using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class TeacherSalaries
    {
        [Key]
        public long Id { get; set; }
        public long TeacherId { get; set; }
        public string Months { get; set; } = "";
        public decimal TotalTeachingHours { get; set; }
        public decimal HourlyRate { get; set; }
        public decimal TotalSalary { get; set; }
        public string Status { get; set; } = "Pending";
        public DateTime? PaidAt { get; set; }
        public string Note { get; set; } = "";
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

    

    }
}