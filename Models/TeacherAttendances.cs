using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class TeacherAttendances
    {
        [Key]
        public long Id { get; set; }
        public long ClassSessionId {get; set;}
        public long TeacherId {get; set;}
        public DateTime CheckInAt {get; set;}
        public DateTime? CheckOutAt {get; set;}
        public string Status {get; set;} = "NotMarked";

        public DateTime? CreatedAt {get; set;}
        public DateTime? UpdatedAt {get; set;}
    
    }
}