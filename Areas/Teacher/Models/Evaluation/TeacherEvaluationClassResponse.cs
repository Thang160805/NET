namespace TTTA.Areas.Teacher.Models.Evaluation
{
    public class TeacherEvaluationClassResponse
    {
        public long ClassId { get; set; }
        public long CourseId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string LevelName { get; set; } = "";
        public int StudentCount { get; set; }
        public int SessionPerWeek { get; set; }
        public int MaxStudents { get; set; }
        public string RoomDisplay { get; set; } = "";
        public string ScheduleDisplay { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string StartDateText { get; set; } = "";
    }
}
