using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class Classes
    {
        [Key]
        public long Id {get; set;}
        public long ScheduleGroupId {get; set;}
        public long CourseId {get; set;}
        public long TeacherId {get; set;}
        public long RoomId {get; set;}
        public string ClassName {get; set;} ="";
        public DateOnly StartDate {get; set;}
        public string Status {get; set;} ="";
        public DateTime? CreatedAt {get; set;}
        public DateTime? UpdatedAt {get; set;}
    
    }
        

}
