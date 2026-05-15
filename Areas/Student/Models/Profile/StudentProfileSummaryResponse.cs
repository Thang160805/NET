namespace TTTA.Areas.Student.Models.Profile
{
    public class StudentProfileSummaryResponse
    {
        public string StudentCode { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string StatusDescription { get; set; } = "";
        public int CurrentClassCount { get; set; }
        public string CurrentClassDescription { get; set; } = "";
        public string PrimaryContact { get; set; } = "";
    }
}
