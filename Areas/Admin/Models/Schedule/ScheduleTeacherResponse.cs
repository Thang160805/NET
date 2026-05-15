namespace TTTA.Areas.Admin.Models.Schedule
{
    public class ScheduleTeacherResponse
    {
        public long TeacherId { get; set; }
        public string TeacherName { get; set; } = "";
        public string Specialization { get; set; } = "";
        public decimal HourlyRate { get; set; }
    }
}
