using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Class
{
    public class TransferClassViewModel
    {
        public TransferClassRequest Request { get; set; } = new TransferClassRequest();
        public List<TransferClassResponse> SourceClasses { get; set; } = new List<TransferClassResponse>();
        public List<TransferClassResponse> TargetClasses { get; set; } = new List<TransferClassResponse>();
        public List<TransferStudentResponse> Students { get; set; } = new List<TransferStudentResponse>();
    }
}
