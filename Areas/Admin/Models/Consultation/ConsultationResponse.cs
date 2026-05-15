using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models.Consultations
{
    public class ConsultationResponse
    {
        public long Id { get; set; }
        public string FullName { get; set; } = "";
        public string Phone { get; set; } = "";
        public long CourseId { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string AvailableTime { get; set; } = "";
        public string Note { get; set; } = "";
        public string Status { get; set; } = "";
        public string AdminNote { get; set; } = "";
        public DateTime? ContactedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}