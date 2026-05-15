using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    public class Rooms
    {
        public long Id {get; set;}
        public string RoomCode {get; set;} = "";
        public string RoomName {get; set;} = "";
        public int Capacity {get; set;}
        public string Location {get; set;} = "";
        public bool Status {get; set;}

    }
}