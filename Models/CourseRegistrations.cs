using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class CourseRegistrations
    {
        public long Id {get; set;}
        public long CourseScheduleGroupId {get; set;}
        public long StudentId {get; set;}
        public string Status {get; set;} = "";
        public DateTime RegisteredAt {get; set;}
    }
}
