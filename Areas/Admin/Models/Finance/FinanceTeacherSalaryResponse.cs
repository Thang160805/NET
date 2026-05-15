namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceTeacherSalaryResponse
    {
        public long TeacherId { get; set; }
        public string TeacherCode { get; set; } = "";
        public string TeacherName { get; set; } = "";
        public string TeacherAvatar { get; set; } = "";
        public string Specialization { get; set; } = "";
        public decimal HourlyRate { get; set; }
        public decimal TotalTeachingHours { get; set; }
        public decimal TotalSalary { get; set; }
        public int CompletedAttendanceCount { get; set; }
        public int IncompleteAttendanceCount { get; set; }
        public string HourlyRateText { get; set; } = "";
        public string TotalTeachingHoursText { get; set; } = "";
        public string TotalSalaryText { get; set; } = "";
        public string SalaryStatus { get; set; } = "";
        public string SalaryStatusText { get; set; } = "";
        public string SalaryStatusClass { get; set; } = "";
        public string PaidAtText { get; set; } = "";
        public string Note { get; set; } = "";
    }
}
