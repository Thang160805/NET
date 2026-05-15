using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Models
{
    [Table("Users")]
    public class Users
    {
        [Key]
        public long Id {get; set;}
        public string FullName {get; set;}="";
        public string? Username {get; set;}
        public string Email {get; set;}="";
        public string? Password {get; set;}
        public string Phone {get; set;} ="";
        public DateOnly BirthOfDate {get; set;}
        public string Address {get; set;} ="";
        public string Role {get; set;} ="";
        public bool? IsActive {get; set;}
        public DateTime? CreatedAt {get; set;}
        public DateTime? UpdatedAt {get; set;}
        public string Avatar {get; set;} = "";
        public Teachers Teacher {get; set;} = null!;
        public Students Student {get; set;} = null!;

    }
}