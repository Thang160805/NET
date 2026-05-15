using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models
{
    public class StudentIndexViewModel
    {
        public List<StudentReponse> Items { get; set; } = new();
        public List<string> SubjectOptions { get; set; } = new();

        public string? Search { get; set; }
        public string? Subject { get; set; }

        public int CurrentPage { get; set; }
        public int PageSize { get; set; } = 6;
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }
    }
}
