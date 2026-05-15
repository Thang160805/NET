using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models
{
    public class TeacherDetailReponse
    {
        public long Id {get; set;}
        public long UserId {get; set;}
        public string? FullName { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Specialization { get; set; }
        public string? Status { get; set; }
        public string? Avatar { get; set; }
        public decimal HourlyRate { get; set; }
        public DateOnly JoinDate { get; set; }
        public string? Address {get; set;}
        public DateOnly BirthOfDate {get; set;}
        public string? Role {get; set;}
    }
}