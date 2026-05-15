using System;
using System.Collections.Generic;

namespace TTTA.Areas.Admin.Models.Home
{
    public class AdminHomeViewModel
    {
        public AdminHomeSummaryResponse Summary { get; set; } = new AdminHomeSummaryResponse();
        public AdminHomeSystemStatusResponse SystemStatus { get; set; } = new AdminHomeSystemStatusResponse();
        public List<AdminHomeRevenuePointResponse> RevenuePoints { get; set; } = new List<AdminHomeRevenuePointResponse>();
        public List<AdminHomeStudentDistributionResponse> StudentDistributions { get; set; } = new List<AdminHomeStudentDistributionResponse>();
        public List<AdminHomeActivityResponse> RecentActivities { get; set; } = new List<AdminHomeActivityResponse>();
        public string RevenueLabelsJson { get; set; } = "[]";
        public string RevenueDataJson { get; set; } = "[]";
        public string StudentLabelsJson { get; set; } = "[]";
        public string StudentDataJson { get; set; } = "[]";
        public string QuarterText { get; set; } = "";
    }

    public class AdminHomeSummaryResponse
    {
        public int TotalStudents { get; set; }
        public decimal StudentGrowthPercent { get; set; }
        public int TotalTeachers { get; set; }
        public int NewTeachersThisMonth { get; set; }
        public int ActiveClasses { get; set; }
        public int TodayClasses { get; set; }
        public decimal MonthRevenue { get; set; }
        public decimal RevenueGrowthPercent { get; set; }
    }

    public class AdminHomeRevenuePointResponse
    {
        public string Label { get; set; } = "";
        public decimal Amount { get; set; }
    }

    public class AdminHomeStudentDistributionResponse
    {
        public string Label { get; set; } = "";
        public int Count { get; set; }
    }

    public class AdminHomeActivityResponse
    {
        public string Type { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string TimeText { get; set; } = "";
        public string Url { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    public class AdminHomeSystemStatusResponse
    {
        public int AttendanceLogPercent { get; set; }
        public int TuitionCollectionPercent { get; set; }
        public int ContentUpdatePercent { get; set; }
        public int PendingItems { get; set; }
        public int DraftItems { get; set; }
        public string StatusText { get; set; } = "Ổn định";
        public bool IsHealthy { get; set; } = true;
    }
}
