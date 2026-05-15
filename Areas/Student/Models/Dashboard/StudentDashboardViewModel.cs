using System.Collections.Generic;

namespace TTTA.Areas.Student.Models.Dashboard
{
    public class StudentDashboardViewModel
    {
        public StudentDashboardSummaryResponse Summary { get; set; } = new StudentDashboardSummaryResponse();
        public StudentDashboardScheduleResponse? NextSchedule { get; set; }
        public List<StudentDashboardMetricResponse> Metrics { get; set; } = new List<StudentDashboardMetricResponse>();
        public List<StudentDashboardScheduleResponse> WeekHighlights { get; set; } = new List<StudentDashboardScheduleResponse>();
        public List<StudentDashboardScheduleResponse> TodaySchedules { get; set; } = new List<StudentDashboardScheduleResponse>();
        public List<StudentDashboardCourseResponse> RecommendedCourses { get; set; } = new List<StudentDashboardCourseResponse>();
        public List<StudentDashboardQuickActionResponse> QuickActions { get; set; } = new List<StudentDashboardQuickActionResponse>();
        public List<StudentDashboardNotificationResponse> Notifications { get; set; } = new List<StudentDashboardNotificationResponse>();
        public List<StudentDashboardTimelineResponse> TodayMilestones { get; set; } = new List<StudentDashboardTimelineResponse>();
        public bool HasStudentProfile { get; set; }
    }
}
