using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    [Table("Teachers")]
    public class Teachers
    {
        [Key]
        public long Id {get; set;}
        public long UserId {get; set;}
        public string? Specialization {get; set;}
        public DateOnly JoinDate {get; set;}
        public string? Status {get; set;}
        public DateTime? CreatedAt {get; set;}
        public DateTime? UpdatedAt {get; set;}
        public Users User {get; set;} = null!;

    
    }
}
