namespace TTTA.Areas.Teacher.Models.Profile
{
    public class TeacherProfileSummaryResponse
    {
        public string TeacherCode { get; set; } = "";
        public string ExperienceText { get; set; } = "";
        public int ManagedClasses { get; set; }
        public string ManagedLevels { get; set; } = "";
        public string MainShiftName { get; set; } = "";
        public string MainShiftTime { get; set; } = "";
    }
}
