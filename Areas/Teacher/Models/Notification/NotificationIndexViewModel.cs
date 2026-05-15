using System.Collections.Generic;

namespace TTTA.Areas.Teacher.Models.Notification
{
    public class NotificationIndexViewModel
    {
        public List<NotificationItemResponse> Items { get; set; } = new List<NotificationItemResponse>();
        public NotificationSummaryResponse Summary { get; set; } = new NotificationSummaryResponse();
        public string? Status { get; set; }
        public string? Type { get; set; }
    }
}
