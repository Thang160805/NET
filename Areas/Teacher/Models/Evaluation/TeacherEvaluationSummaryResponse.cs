namespace TTTA.Areas.Teacher.Models.Evaluation
{
    public class TeacherEvaluationSummaryResponse
    {
        public string TeacherName { get; set; } = "";
        public int TotalClasses { get; set; }
        public int TotalStudents { get; set; }
        public int ActiveClasses { get; set; }
        public int UpcomingClasses { get; set; }
    }
}
