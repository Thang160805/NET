using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Class
{
    public class ClassIndexViewModel
    {
        public List<ClassReponse> Items { get; set; } = new();

        public string? Search { get; set; }
        public string? Status { get; set; }

        public int CurrentPage { get; set; }
        public int PageSize { get; set; } = 6;
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }

        public int ActiveCount { get; set; }
        public int PlannedCount { get; set; }
    }
}
