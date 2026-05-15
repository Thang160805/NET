using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class CourseRegistrationSelections
    {
        [Key]
        public long Id { get; set; }
        public long CourseId { get; set; }
        public long StudentId { get; set; }
        public long CourseScheduleGroupId { get; set; }
        public string Status { get; set; } = "";
        public DateTime SelectedAt { get; set; }
    }
}