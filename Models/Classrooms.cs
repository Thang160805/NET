using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class Classrooms
    {
        [Key]
        public long Id {get; set;}
        public string RoomCode {get; set;} ="";
        public string RoomName {get; set;} ="";
        public int Capacity {get; set;}
        public string Description {get; set;} ="";
        public DateTime? CreatedAt {get; set;}
        public DateTime? UpdatedAt {get; set;}

    }
}