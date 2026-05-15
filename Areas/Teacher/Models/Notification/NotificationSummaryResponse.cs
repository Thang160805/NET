namespace TTTA.Areas.Teacher.Models.Notification
{
    public class NotificationSummaryResponse
    {
        public int TotalItems { get; set; }
        public int UnreadCount { get; set; }
        public int ReadCount { get; set; }
        public int TodayCount { get; set; }
    }
}
