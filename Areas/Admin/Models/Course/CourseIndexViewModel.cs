using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models.Course
{
    public class CourseIndexViewModel
    {
        public List<CourseResponse> Items { get; set; } = new();

        public string? Search { get; set; }
        public string? Level { get; set; }

        public int CurrentPage { get; set; }
        public int PageSize { get; set; } = 6;
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }
    
        
    }
}