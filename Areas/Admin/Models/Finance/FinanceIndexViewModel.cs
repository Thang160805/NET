using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceIndexViewModel
    {
        public FinanceFilterResponse Filter { get; set; } = new FinanceFilterResponse();
        public FinanceTeacherSalarySummaryResponse SalarySummary { get; set; } = new FinanceTeacherSalarySummaryResponse();
        public List<FinanceTeacherOptionResponse> TeacherOptions { get; set; } = new List<FinanceTeacherOptionResponse>();
        public List<FinanceTeacherSalaryResponse> TeacherSalaries { get; set; } = new List<FinanceTeacherSalaryResponse>();
        public List<FinanceTeacherSalaryAttendanceResponse> SalaryAttendances { get; set; } = new List<FinanceTeacherSalaryAttendanceResponse>();
    }
}
