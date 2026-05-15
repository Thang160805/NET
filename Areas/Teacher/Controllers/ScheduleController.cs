using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Teacher.Models.Schedule;
using TTTA.Models;

namespace TTTA.Areas.Teacher.Controllers
{
    [Area("Teacher")]
    public class ScheduleController : Controller
    {
        private readonly DataContext _context;
        public ScheduleController(DataContext dataContext)
        {
            _context = dataContext;
        }

        public async Task<IActionResult> Index()
        {
            var role = HttpContext.Session.GetString("TeacherRole");
            if (role != "Teacher")
            {
                return RedirectToAction("Index", "Login");
            }

            var teacherUserIdText = HttpContext.Session.GetString("TeacherId");
            if (string.IsNullOrWhiteSpace(teacherUserIdText) || !long.TryParse(teacherUserIdText, out var teacherUserId))
            {
                TempData["ToastMessage"] = "Phiên đăng nhập không hợp lệ.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index", "Login");
            }

            var teacher = await _context.Teachers
                .AsNoTracking()
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.UserId == teacherUserId);

            if (teacher == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy thông tin giáo viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index", "Login");
            }

            var scheduleRows = await _context.Classes
                .AsNoTracking()
                .Where(classes => classes.TeacherId == teacher.Id)
                .Join(
                    _context.CourseSchedules.AsNoTracking(),
                    classes => classes.ScheduleGroupId,
                    courseSchedule => courseSchedule.ScheduleGroupId,
                    (classes, courseSchedule) => new
                    {
                        ClassId = classes.Id,
                        classes.CourseId,
                        classes.RoomId,
                        classes.ClassName,
                        CourseScheduleId = classes.ScheduleGroupId,
                        courseSchedule.DayOfWeek,
                        courseSchedule.StartTime,
                        courseSchedule.EndTime
                    })
                .Join(
                    _context.Rooms.AsNoTracking(),
                    item => item.RoomId,
                    room => room.Id,
                    (item, room) => new
                    {
                        item.ClassId,
                        item.CourseId,
                        item.RoomId,
                        item.ClassName,
                        item.CourseScheduleId,
                        item.DayOfWeek,
                        item.StartTime,
                        item.EndTime,
                        room.RoomName,
                        room.RoomCode
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.CourseId,
                    course => course.Id,
                    (item, course) => new TeacherScheduleItemResponse
                    {
                        ClassId = item.ClassId,
                        CourseId = item.CourseId,
                        RoomId = item.RoomId,
                        CourseScheduleId = item.CourseScheduleId,
                        ClassName = item.ClassName,
                        CourseName = course.CourseName,
                        CourseCode = course.CourseCode,
                        DayOfWeek = item.DayOfWeek,
                        DayText = TranslateDayOfWeek(item.DayOfWeek),
                        TimeText = item.StartTime.ToString("HH:mm") + " - " + item.EndTime.ToString("HH:mm"),
                        ScheduleText = TranslateDayOfWeek(item.DayOfWeek) + " • " + item.StartTime.ToString("HH:mm") + " - " + item.EndTime.ToString("HH:mm"),
                        RoomName = item.RoomName,
                        RoomCode = item.RoomCode,
                        StartTime = item.StartTime,
                        EndTime = item.EndTime
                    })
                .ToListAsync();

            var now = DateTime.Now;
            var currentDate = DateOnly.FromDateTime(now);
            var startOfWeek = GetStartOfWeek(currentDate);

            foreach (var item in scheduleRows)
            {
                var scheduleDate = GetDateInCurrentWeek(startOfWeek, item.DayOfWeek);
                var startDateTime = scheduleDate.ToDateTime(item.StartTime);
                var endDateTime = scheduleDate.ToDateTime(item.EndTime);

                if (now >= startDateTime && now <= endDateTime)
                {
                    item.StatusText = "Đang diễn ra";
                    item.StatusClass = "border-emerald-100 bg-emerald-50 text-emerald-700";
                    item.ActionText = "Điểm danh";
                }
                else if (now < startDateTime)
                {
                    item.StatusText = "Sắp diễn ra";
                    item.StatusClass = "border-blue-100 bg-blue-50 text-blue-700";
                    item.ActionText = "Chuẩn bị";
                }
                else
                {
                    item.StatusText = "Đã dạy";
                    item.StatusClass = "border-amber-100 bg-amber-50 text-amber-700";
                    item.ActionText = "Xem lại";
                }
            }

            var weeklySchedules = scheduleRows
                .OrderBy(s => GetDayOrder(s.DayOfWeek))
                .ThenBy(s => s.StartTime)
                .ThenBy(s => s.ClassName)
                .ToList();

            var todaySchedules = weeklySchedules
                .Where(s => GetDateInCurrentWeek(startOfWeek, s.DayOfWeek) == currentDate)
                .ToList();

            var nearestSchedule = weeklySchedules
                .Select(s => new
                {
                    Item = s,
                    ScheduleDate = GetDateInCurrentWeek(startOfWeek, s.DayOfWeek),
                    StartDateTime = GetDateInCurrentWeek(startOfWeek, s.DayOfWeek).ToDateTime(s.StartTime)
                })
                .Where(x => x.StartDateTime >= now)
                .OrderBy(x => x.StartDateTime)
                .Select(x => x.Item)
                .FirstOrDefault();

            var roomNames = weeklySchedules
                .Select(s => s.RoomName)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct()
                .OrderBy(s => s)
                .ToList();

            var summary = new TeacherScheduleSummaryResponse
            {
                TeacherName = teacher.User.FullName,
                TotalSessions = weeklySchedules.Count,
                TotalClasses = weeklySchedules.Select(s => s.ClassId).Distinct().Count(),
                TotalRooms = weeklySchedules.Select(s => s.RoomId).Distinct().Count(),
                RoomSummary = roomNames.Count == 0 ? "Chưa có phòng học" : string.Join(", ", roomNames),
                NearestSessionTime = nearestSchedule?.TimeText ?? "Không còn lịch",
                NearestSessionClassName = nearestSchedule?.ClassName ?? "Tuần này đã xong",
                NearestSessionDayText = nearestSchedule?.DayText ?? "Tuần hiện tại"
            };

            var model = new TeacherScheduleViewModel
            {
                Summary = summary,
                WeeklySchedules = weeklySchedules,
                TodaySchedules = todaySchedules
            };

            return View(model);
        }

        private static int GetDayOrder(string dayOfWeek)
        {
            return dayOfWeek switch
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

        private static string TranslateDayOfWeek(string dayOfWeek)
        {
            return dayOfWeek switch
            {
                "Monday" => "Thứ 2",
                "Tuesday" => "Thứ 3",
                "Wednesday" => "Thứ 4",
                "Thursday" => "Thứ 5",
                "Friday" => "Thứ 6",
                "Saturday" => "Thứ 7",
                "Sunday" => "Chủ nhật",
                _ => dayOfWeek
            };
        }

        private static DateOnly GetStartOfWeek(DateOnly date)
        {
            var dayOfWeek = date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
            return date.AddDays(1 - dayOfWeek);
        }

        private static DateOnly GetDateInCurrentWeek(DateOnly startOfWeek, string dayOfWeek)
        {
            return startOfWeek.AddDays(GetDayOrder(dayOfWeek) - 1);
        }
    }
}
