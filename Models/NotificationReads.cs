using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class NotificationReads
    {
        [Key]
        public long Id { get; set; }
        public long NotificationId { get; set; }
        public long UserId { get; set; }
        public bool IsRead { get; set; } = false;
        public DateTime ReadAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}