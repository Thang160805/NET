using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class Enrollments
    {
        [Key]
        public long Id {get; set;}
        public long StudentId {get; set;}
        public long ClassId {get; set;}
        public string Status {get; set;} = "";
        public DateTime? CreatedAt {get; set;}
        public DateTime? UpdatedAt {get; set;}
        public Classes Class {get; set;} = null!;
    
    }
}