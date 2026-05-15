using System;

namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceFilterResponse
    {
        public string SalaryMonth { get; set; } = "";
        public string PeriodText { get; set; } = "";
        public long? TeacherId { get; set; }
        public DateOnly FromDate { get; set; }
        public DateOnly ToDate { get; set; }
    }
}
