using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class Grades
    {
        [Key]
        public long Id { get; set; }
        public long StudentId { get; set; }
        public long ClassId {get; set;}
        public string GradeType { get; set; } = "";
        public double Score { get; set; }
        public string Comment { get; set; } = "";
        public DateTime? GradedAt { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}