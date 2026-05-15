using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class TeacherReports
    {
        [Key]
        public long Id { get; set; }
        public long TeacherId { get; set; }
        public long ClassId { get; set; }
        public string EvaluationType { get; set; } = "";
        public string TaughtContent { get; set; } = "";
        public string ClassEvaluation { get; set; } = "";
        public string NextPlan { get; set; } = "";
        public string AttachmentsJson { get; set; } = "";
        public bool IsRead { get; set; } = false;
        public DateTime ReadAt { get; set; }
        public DateTime SubmittedAt { get; set; } = DateTime.Now;

    }
}