using System.Collections.Generic;

namespace TTTA.Areas.Teacher.Models.Evaluation
{
    public class TeacherEvaluationViewModel
    {
        public TeacherEvaluationSummaryResponse Summary { get; set; } = new TeacherEvaluationSummaryResponse();
        public long? SelectedClassId { get; set; }
        public List<TeacherEvaluationClassResponse> Classes { get; set; } = new List<TeacherEvaluationClassResponse>();
        public TeacherEvaluationSelectedClassResponse SelectedClass { get; set; } = new TeacherEvaluationSelectedClassResponse();
        public List<TeacherEvaluationStudentResponse> Students { get; set; } = new List<TeacherEvaluationStudentResponse>();
    }
}
