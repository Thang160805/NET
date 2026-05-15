using System;

namespace TTTA.Areas.Admin.Models.Schedule
{
    public static class ScheduleUiHelper
    {
        public static string NormalizeDayOfWeek(string? dayOfWeek)
        {
            return (dayOfWeek ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "monday" or "thứ 2" or "thu 2" => "Monday",
                "tuesday" or "thứ 3" or "thu 3" => "Tuesday",
                "wednesday" or "thứ 4" or "thu 4" => "Wednesday",
                "thursday" or "thứ 5" or "thu 5" => "Thursday",
                "friday" or "thứ 6" or "thu 6" => "Friday",
                "saturday" or "thứ 7" or "thu 7" => "Saturday",
                "sunday" or "chủ nhật" or "chu nhat" => "Sunday",
                _ => string.Empty
            };
        }

        public static string GetDayLabel(string? dayOfWeek)
        {
            return NormalizeDayOfWeek(dayOfWeek) switch
            {
                "Monday" => "Thứ 2",
                "Tuesday" => "Thứ 3",
                "Wednesday" => "Thứ 4",
                "Thursday" => "Thứ 5",
                "Friday" => "Thứ 6",
                "Saturday" => "Thứ 7",
                "Sunday" => "Chủ nhật",
                _ => string.IsNullOrWhiteSpace(dayOfWeek) ? "Chưa cập nhật" : dayOfWeek.Trim()
            };
        }

        public static int GetDayOrder(string? dayOfWeek)
        {
            return NormalizeDayOfWeek(dayOfWeek) switch
            {
                "Monday" => 1,
                "Tuesday" => 2,
                "Wednesday" => 3,
                "Thursday" => 4,
                "Friday" => 5,
                "Saturday" => 6,
                "Sunday" => 7,
                _ => 99
            };
        }
    }
}
