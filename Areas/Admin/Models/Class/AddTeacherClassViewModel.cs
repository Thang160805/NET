using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models.Class
{
    public class AddTeacherClassViewModel
    {
        public List<ClassItemViewModel> ClassItemViews {get; set;} = new List<ClassItemViewModel>();
        public List<TeacherItemViewModel> TeacherItemViews {get; set;} = new List<TeacherItemViewModel>();
        public long? SelectedClassId { get; set; }
    }
}