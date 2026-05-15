using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    [Table("Students")]
    public class Students
    {
        [Key]
        public long Id {get; set;}
        public long UserId {get; set;}
        public long? ParentId {get; set;}
        public string Level {get; set;} ="";
        public string Status {get; set;} ="";
        
        public DateTime? CreatedAt {get; set;}
        public DateTime? UpdatedAt {get; set;}
        public Users User {get; set;} = null!;
        public Parents Parent {get; set;} = null!;
    
    }
}