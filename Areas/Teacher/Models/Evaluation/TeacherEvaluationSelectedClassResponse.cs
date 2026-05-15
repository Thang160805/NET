namespace TTTA.Areas.Teacher.Models.Evaluation
{
    public class TeacherEvaluationSelectedClassResponse
    {
        public long ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string LevelName { get; set; } = "";
        public string TeacherName { get; set; } = "";
        public string RoomDisplay { get; set; } = "";
        public string ScheduleDisplay { get; set; } = "";
        public string StartDateText { get; set; } = "";
        public int StudentCount { get; set; }
    }
}
