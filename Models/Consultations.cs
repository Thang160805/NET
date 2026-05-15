using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class Consultations
    {
        [Key]
        public long Id { get; set; }
        public string FullName { get; set; } = "";
        public string Phone { get; set; } = "";
        public long CourseId { get; set; }
        public string AvailableTime { get; set; } = "";
        public string Note { get; set; } = "";
        public string Status { get; set; } = "New";
        public string AdminNote { get; set; } = "";
        public DateTime? ContactedAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}