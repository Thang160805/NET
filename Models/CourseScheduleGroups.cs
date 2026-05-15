using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class CourseScheduleGroups
    {
        [Key]
        public long Id { get; set; }
        public long CourseId {get; set;}
        public long? TeacherId {get; set;}
        public string GroupName {get; set;} = "";
        public DateTime? CreatedAt {get; set;}
    }
}
