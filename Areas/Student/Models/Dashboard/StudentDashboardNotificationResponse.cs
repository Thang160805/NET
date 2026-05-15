namespace TTTA.Areas.Student.Models.Dashboard
{
    public class StudentDashboardNotificationResponse
    {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string TypeText { get; set; } = "";
        public string CardClass { get; set; } = "";
        public bool IsImportant { get; set; }
    }
}
