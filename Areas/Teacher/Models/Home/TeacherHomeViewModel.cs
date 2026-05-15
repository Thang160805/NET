using System.Collections.Generic;

namespace TTTA.Areas.Teacher.Models.Home
{
    public class TeacherHomeViewModel
    {
        public TeacherHomeSummaryResponse Summary { get; set; } = new TeacherHomeSummaryResponse();
        public List<TeacherHomePendingClassResponse> PendingClasses { get; set; } = new List<TeacherHomePendingClassResponse>();
        public TeacherHomeNextSessionResponse NextSession { get; set; } = new TeacherHomeNextSessionResponse();
        public List<TeacherHomeQuickNoteResponse> QuickNotes { get; set; } = new List<TeacherHomeQuickNoteResponse>();
    }
}
