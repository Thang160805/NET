using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class ClassSessions
    {
        [Key]
        public long Id { get; set; }
        public long? ClassId { get; set; }
        public int SessionNumber { get; set; }
        public DateOnly StudyDate { get; set; }
        public bool IsAttendanceTaken { get; set; }
        public bool IsLocked { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
