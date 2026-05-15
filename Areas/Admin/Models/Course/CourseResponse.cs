using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models.Course
{
    public class CourseResponse
    {
        public long Id {get; set;}
        public string CourseCode {get; set;} = "";
        public string CourseName {get; set;} = "";
        
        public string Level {get; set;} = "";
        public int Duration {get; set;}
        public decimal Price {get; set;}
        public decimal TeacherSalary {get; set;}
        public DateTime? RegistrationEndDate {get; set;}
        public DateTime? EndDate {get; set;}
        public string Status {get; set;} = "";

    }
}
