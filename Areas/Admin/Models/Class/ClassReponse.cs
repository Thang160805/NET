using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models.Class
{
    public class ClassReponse
    {
        public long Id { get; set; }
        public long CourseId { get; set; }
        public string ClassName { get; set; } = "";
        public string TeacherName {get; set;} = "";
        public int CountTeacherInClass {get; set;}
        public int CurrentStudentCount { get; set; }
        public int MaxStudents { get; set; }
        public List<CourseScheduleItemView> Schedules { get; set; } = new();
        public string Status { get; set; } = "";
    }

    public class CourseScheduleItemView
    {
        public long Id { get; set; }
        public string DayOfWeek { get; set; } = "";
        public TimeOnly StartTime { get; set; }

        }
    }
        
