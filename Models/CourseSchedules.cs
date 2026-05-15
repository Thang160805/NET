using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class CourseSchedules
    {
        [Key]
        public long Id {get; set;}
        public long ScheduleGroupId {get; set;}
        public string DayOfWeek {get; set;} = "";
        public TimeOnly StartTime {get; set;}
        public TimeOnly EndTime {get; set;}
        public DateTime? CreatedAt {get; set;}
        public DateTime? UpdatedAt {get; set;}
    
    }
}