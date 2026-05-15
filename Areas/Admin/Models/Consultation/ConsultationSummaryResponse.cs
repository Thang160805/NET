using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TTTA.Areas.Admin.Models.Consultations
{
    public class ConsultationSummaryResponse
    {
        public int TotalItems { get; set; }
        public int NewCount { get; set; }
        public int ContactingCount { get; set; }
        public int ContactedCount { get; set; }
        public int TodayCount { get; set; }
    }
}