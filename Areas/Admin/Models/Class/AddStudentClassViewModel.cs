using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models.Class
{
    public class AddStudentClassViewModel
    {
        public List<CourseScheduleOptionViewModel> ScheduleItemViews {get; set;} = new List<CourseScheduleOptionViewModel>();
        public List<ClassItemViewModel> ClassItemViews {get; set;} = new List<ClassItemViewModel>();
        public List<StudentItemViewModel> StudentItemViews {get; set;} = new List<StudentItemViewModel>();
        public long? SelectedCourseScheduleId {get; set;}
        public long? SelectedCourseId {get; set;}
        public long? SelectedClassId {get; set;}
    }
}
