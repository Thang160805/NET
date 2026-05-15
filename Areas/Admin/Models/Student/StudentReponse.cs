using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models
{
    public class StudentReponse
    {
        public long Id {get; set;}
        public string FullName {get; set;} = "";
        public DateOnly BirdOfDate {get; set;}
        public string Class {get; set;} ="";
        public string ParentFullName {get; set;} ="";
        public string ParentPhone {get; set;} ="";
        public string Status {get; set;} ="";

    }
}
