using System.Collections.Generic;
using Microsoft.AspNetCore.Http;

namespace TTTA.Areas.Teacher.Models.Report
{
    public class TeachingReportSubmitRequest
    {
        public long ClassId { get; set; }
        public string EvaluationType { get; set; } = "DinhKy";
        public string TaughtContent { get; set; } = "";
        public string ClassEvaluation { get; set; } = "";
        public string NextPlan { get; set; } = "";
        public List<IFormFile> Files { get; set; } = new List<IFormFile>();
    }
}
