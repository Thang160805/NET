using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models
{
    public class StudentRequest
    {
        public string FullName {get; set;} = "";
        public string Email {get; set;} ="";
        public DateOnly BirthOfDate {get; set;}
        public string Phone {get; set;} ="";
        public string Address {get; set;} ="";
        public string ParentFullName {get; set;}="";
        public string ParentPhone {get; set;} ="";
        public string ParentEmail {get; set;} ="";
        public string Relationship {get; set;} ="";
        public string ParentAddress {get; set;} ="";
        public string Level {get; set;} ="";
        public string Status {get; set;} ="";

    }
}