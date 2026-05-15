using System;

namespace TTTA.Areas.Teacher.Models.Notification
{
    public class NotificationItemResponse
    {
        public long Id { get; set; }
        public string Title { get; set; } = "";
        public string Content { get; set; } = "";
        public string TargetRole { get; set; } = "";
        public long? TargetClassId { get; set; }
        public string Type { get; set; } = "";
        public string TypeText { get; set; } = "";
        public string TypeClass { get; set; } = "";
        public string Url { get; set; } = "";
        public string OpenUrl { get; set; } = "";
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }
        public string CreatedAtText { get; set; } = "";
    }
}
