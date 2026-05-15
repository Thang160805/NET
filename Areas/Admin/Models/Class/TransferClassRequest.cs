using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Class
{
    public class TransferClassRequest
    {
        public long? SourceClassId { get; set; }
        public long? TargetClassId { get; set; }
        public List<long> StudentIds { get; set; } = new List<long>();
    }
}
