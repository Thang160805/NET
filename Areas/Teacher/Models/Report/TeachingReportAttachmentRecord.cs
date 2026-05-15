namespace TTTA.Areas.Teacher.Models.Report
{
    public class TeachingReportAttachmentRecord
    {
        public string OriginalFileName { get; set; } = "";
        public string StoredFileName { get; set; } = "";
        public string RelativeUrl { get; set; } = "";
        public string ContentType { get; set; } = "";
        public long Size { get; set; }
    }
}
