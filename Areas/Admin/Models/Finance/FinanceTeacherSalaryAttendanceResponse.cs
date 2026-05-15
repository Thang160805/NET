namespace TTTA.Areas.Admin.Models.Finance
{
    public class FinanceTeacherSalaryAttendanceResponse
    {
        public long AttendanceId { get; set; }
        public long TeacherId { get; set; }
        public string TeacherName { get; set; } = "";
        public string TeacherCode { get; set; } = "";
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string SessionText { get; set; } = "";
        public string CheckInAtText { get; set; } = "";
        public string CheckOutAtText { get; set; } = "";
        public decimal WorkedHours { get; set; }
        public decimal HourlyRate { get; set; }
        public decimal SalaryAmount { get; set; }
        public string WorkedHoursText { get; set; } = "";
        public string HourlyRateText { get; set; } = "";
        public string SalaryAmountText { get; set; } = "";
        public string AttendanceStatus { get; set; } = "";
        public string AttendanceStatusText { get; set; } = "";
        public string AttendanceStatusClass { get; set; } = "";
        public bool IsValidForSalary { get; set; }
    }
}
