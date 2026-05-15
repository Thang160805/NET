using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceStudentTuitionReportViewModel
    {
        public long? CourseId { get; set; }
        public long? ClassId { get; set; }
        public List<FinanceCourseOptionResponse> CourseOptions { get; set; } = new List<FinanceCourseOptionResponse>();
        public List<FinanceClassOptionResponse> ClassOptions { get; set; } = new List<FinanceClassOptionResponse>();
        public List<FinanceStudentTuitionRowResponse> Rows { get; set; } = new List<FinanceStudentTuitionRowResponse>();
        public string TotalExpectedText { get; set; } = "";
        public string TotalPaidText { get; set; } = "";
        public string TotalRemainingText { get; set; } = "";
        public int StudentCount { get; set; }
    }
}
