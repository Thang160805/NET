using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class Notifications
    {
        [Key]
        public long Id { get; set; }
        public string Title { get; set; } = "";
        public string Content { get; set; } = "";
        public string TargetRole { get; set; } = "";
        public long TargetClassId { get; set; } 
        public string Type { get; set; } = "System";
        public string Url { get; set; } = "";
        public DateTime SentAt { get; set; } = DateTime.Now;
        public long CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    
    }
}