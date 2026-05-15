using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models
{
    public class TeacherReponse
    {
        public long UserId {get; set;}
        public string? Avatar { get; set; }
        public string? FullName { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Specialization { get; set; }
        public string? Status { get; set; }
    }
}