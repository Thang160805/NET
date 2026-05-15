namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceTeacherSalarySummaryResponse
    {
        public int TotalTeachers { get; set; }
        public int CompletedAttendanceCount { get; set; }
        public int IncompleteAttendanceCount { get; set; }
        public decimal TotalTeachingHours { get; set; }
        public decimal TotalSalary { get; set; }
        public string TotalTeachingHoursText { get; set; } = "";
        public string TotalSalaryText { get; set; } = "";
        public string AverageHourlyRateText { get; set; } = "";
    }
}
