using System.Collections.Generic;

namespace TTTA.Areas.Teacher.Models.Report
{
    public class TeachingReportPageViewModel
    {
        public TeachingReportSubmitRequest Request { get; set; } = new TeachingReportSubmitRequest();
        public List<TeachingReportClassOption> Classes { get; set; } = new List<TeachingReportClassOption>();
        public int SentReportCount { get; set; }
    }
}
