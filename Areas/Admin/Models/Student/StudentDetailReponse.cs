using System;

namespace TTTA.Areas.Admin.Models
{
    public class StudentDetailReponse
    {
        public long Id { get; set; }
        public long UserId { get; set; }
        public string FullName { get; set; } = "";
        public DateOnly BirdthOfDate { get; set; }
        public string Phone { get; set; } = "";
        public string Email { get; set; } = "";
        public string Address { get; set; } = "";
        public string Level { get; set; } = "";
        public string CurrentClassText { get; set; } = "";
        public string Status { get; set; } = "";
        public string ParentFullName { get; set; } = "";
        public string ParentPhone { get; set; } = "";
        public string ParentEmail { get; set; } = "";
        public string Relationship { get; set; } = "";
        public string ParentAddress { get; set; } = "";
        public string Role { get; set; } = "";
    }
}
