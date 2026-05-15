using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models.Consultations
{
    public class ConsultationIndexViewModel
    {
        public List<ConsultationResponse> Items { get; set; } = new();
        public ConsultationSummaryResponse Summary { get; set; } = new();
        public string? Search { get; set; }
        public string? Status { get; set; }
        public int CurrentPage { get; set; }
        public int PageSize { get; set; }
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }
    }
}