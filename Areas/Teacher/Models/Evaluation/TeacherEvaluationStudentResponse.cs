namespace TTTA.Areas.Teacher.Models.Evaluation
{
    public class TeacherEvaluationStudentResponse
    {
        public long StudentId { get; set; }
        public string StudentName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string EnrollmentStatus { get; set; } = "";
    }
}
