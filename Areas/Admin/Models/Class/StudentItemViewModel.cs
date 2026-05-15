using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models.Class
{
    public class StudentItemViewModel
    {
        public long Id {get; set;}
        public string StudentName {get; set;}="";
        public string RegistrationSummary {get; set;} = "";
        public bool IsAlreadyInClass {get; set;}
    }
}
