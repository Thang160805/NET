using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class StudentAttendanceScores
    {
        [Key]
        public long Id { get; set; }
        public long StudentId { get; set; }
        public long ClassId { get; set; }
        public int TotalSessions { get; set; }
        public int PresentCount { get; set; }
        public int LateCount { get; set; }
        public int ExcusedAbsentCount { get; set; }
        public int UnexcusedAbsentCount { get; set; }
        public decimal DeductionScore { get; set; }
        public decimal AttendanceScore { get; set; }
        public decimal MinimumRequiredScore { get; set; }
        public bool IsStudyBlocked { get; set; } = false;
        public string BlockReason { get; set; } = "";
        public DateTime? BlockedAt { get; set; }
        public DateTime CalculatedAt { get; set; } = DateTime.Now;
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    
    }
}
