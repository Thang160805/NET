using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Notification
{
    public class NotificationCreateViewModel
    {
        public NotificationCreateRequest Request { get; set; } = new NotificationCreateRequest();
        public List<NotificationOptionResponse> ClassOptions { get; set; } = new List<NotificationOptionResponse>();
    }
}
