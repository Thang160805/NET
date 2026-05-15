namespace TTTA.Areas.Admin.Models.Notification
{
    public class NotificationCreateRequest
    {
        public string Title { get; set; } = "";
        public string Content { get; set; } = "";
        public string TargetRole { get; set; } = "Teacher";
        public long? TargetClassId { get; set; }
        public string Type { get; set; } = "System";
        public string Url { get; set; } = "";
    }
}
