using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class Attendances
    {
        [Key]
        public long Id { get; set; }
        public long ClassSessionId { get; set; }
        public long StudentId { get; set; }
        public string Status { get; set; } = "";
        public string Note { get; set; } = "";
        public DateTime MarkedAt { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    
    }
}