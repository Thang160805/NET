using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Teacher.Models.Home;
using TTTA.Models;

namespace TTTA.Areas.Teacher.Controllers
{
    [Area("Teacher")]
    public class HomeController : Controller
    {
        private readonly DataContext _context;
        public HomeController(DataContext dataContext)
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
                        item.ClassName,
                        item.DayOfWeek,
                        item.StartTime,
                        item.EndTime,
                        RoomName = room.RoomName,
                        RoomCode = room.RoomCode
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.CourseId,
                    course => course.Id,
                    (item, course) => new TeacherHomePendingClassResponse
                    {
                        ClassId = item.ClassId,
                        ClassName = item.ClassName,
                        CourseName = course.CourseName,
                        RoomDisplay = string.IsNullOrWhiteSpace(item.RoomCode) ? item.RoomName : item.RoomName + " (" + item.RoomCode + ")",
                        DayOfWeek = item.DayOfWeek,
                        DayText = TranslateDayOfWeek(item.DayOfWeek),
                        TimeText = item.StartTime.ToString("HH:mm") + " - " + item.EndTime.ToString("HH:mm"),
                        StartTime = item.StartTime,
                        EndTime = item.EndTime
                    })
                .ToListAsync();

            var classIds = scheduleRows
                .Select(x => x.ClassId)
                .Distinct()
                .ToList();

            var studentCounts = classIds.Count == 0
                ? new Dictionary<long, int>()
                : await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => classIds.Contains(e.ClassId))
                    .GroupBy(e => e.ClassId)
                    .ToDictionaryAsync(g => g.Key, g => g.Count());

            var today = DateOnly.FromDateTime(DateTime.Now);
            var now = DateTime.Now;
            var todayEnglish = GetEnglishDayOfWeek(today.DayOfWeek);

            var todaySchedules = scheduleRows
                .Where(x => x.DayOfWeek == todayEnglish)
                .OrderBy(x => x.StartTime)
                .ThenBy(x => x.ClassName)
                .ToList();

            var todayClassIds = todaySchedules
                .Select(x => x.ClassId)
                .Distinct()
                .ToList();

            var todaySessions = todayClassIds.Count == 0
                ? new List<ClassSessions>()
                : await _context.ClassSessions
                    .AsNoTracking()
                    .Where(cs => cs.ClassId.HasValue && todayClassIds.Contains(cs.ClassId.Value) && cs.StudyDate == today)
                    .ToListAsync();

            foreach (var item in todaySchedules)
            {
                item.StudentCount = studentCounts.GetValueOrDefault(item.ClassId);

                var session = todaySessions.FirstOrDefault(x => x.ClassId == item.ClassId);
                if (session != null && session.IsAttendanceTaken)
                {
                    item.StatusText = "Đã điểm danh";
                    item.StatusClass = "border-emerald-100 bg-emerald-50 text-emerald-700";
                    item.ActionText = "Xem lại";
                    item.ActionController = "Attendance";
                }
                else if (now > today.ToDateTime(item.EndTime))
                {
                    item.StatusText = "Chưa điểm danh";
                    item.StatusClass = "border-amber-100 bg-amber-50 text-amber-700";
                    item.ActionText = "Cập nhật";
                    item.ActionController = "Attendance";
                }
                else if (now >= today.ToDateTime(item.StartTime) && now <= today.ToDateTime(item.EndTime))
                {
                    item.StatusText = "Đang diễn ra";
                    item.StatusClass = "border-blue-100 bg-blue-50 text-blue-700";
                    item.ActionText = "Điểm danh";
                    item.ActionController = "Attendance";
                }
                else
                {
                    item.StatusText = "Sắp diễn ra";
                    item.StatusClass = "border-slate-200 bg-slate-100 text-slate-700";
                    item.ActionText = "Xem lớp";
                    item.ActionController = "Schedule";
                }
            }

            var nextSchedule = scheduleRows
                .Select(x => new
                {
                    Item = x,
                    ScheduleDate = GetDateInCurrentWeek(today, x.DayOfWeek),
                    StartDateTime = GetDateInCurrentWeek(today, x.DayOfWeek).ToDateTime(x.StartTime)
                })
                .Where(x => x.StartDateTime >= now)
                .OrderBy(x => x.StartDateTime)
                .FirstOrDefault();

            var todayStudentCount = todaySchedules.Sum(x => x.StudentCount);
            var attendanceDoneCount = todaySchedules.Count(x => x.StatusText == "Đã điểm danh");
            var pendingCount = todaySchedules.Count(x => x.StatusText == "Chưa điểm danh" || x.StatusText == "Đang diễn ra");

            var quickNotes = new List<TeacherHomeQuickNoteResponse>();
            if (pendingCount > 0)
            {
                quickNotes.Add(new TeacherHomeQuickNoteResponse
                {
                    NoteText = "Còn " + pendingCount + " lớp cần hoàn thành điểm danh trong ngày."
                });
            }

            if (nextSchedule != null)
            {
                quickNotes.Add(new TeacherHomeQuickNoteResponse
                {
                    NoteText = "Buổi tiếp theo là lớp " + nextSchedule.Item.ClassName + " lúc " + nextSchedule.Item.TimeText + "."
                });
            }

            if (!quickNotes.Any())
            {
                quickNotes.Add(new TeacherHomeQuickNoteResponse
                {
                    NoteText = "Hôm nay giáo viên chưa có nhắc việc đặc biệt nào cần xử lý."
                });
            }

            var model = new TeacherHomeViewModel
            {
                Summary = new TeacherHomeSummaryResponse
                {
                    TeacherName = teacher.User.FullName,
                    TotalTodayClasses = todaySchedules.Count,
                    MorningClasses = todaySchedules.Count(x => x.StartTime.Hour < 12),
                    AfternoonClasses = todaySchedules.Count(x => x.StartTime.Hour >= 12 && x.StartTime.Hour < 18),
                    EveningClasses = todaySchedules.Count(x => x.StartTime.Hour >= 18),
                    ExpectedStudents = todayStudentCount,
                    AttendanceDoneText = attendanceDoneCount + "/" + todaySchedules.Count,
                    RemainingAttendance = Math.Max(todaySchedules.Count - attendanceDoneCount, 0),
                    PendingTasks = pendingCount + quickNotes.Count
                },
                PendingClasses = todaySchedules,
                NextSession = nextSchedule == null
                    ? new TeacherHomeNextSessionResponse
                    {
                        Title = "Chưa có buổi kế tiếp",
                        TimeText = "Không còn lịch gần",
                        Description = "Giáo viên hiện không có lớp sắp bắt đầu."
                    }
                    : new TeacherHomeNextSessionResponse
                    {
                        Title = nextSchedule.Item.ClassName,
                        TimeText = nextSchedule.Item.DayText + " • " + nextSchedule.Item.TimeText,
                        Description = nextSchedule.Item.RoomDisplay + " • " + nextSchedule.Item.StudentCount + " học sinh • " + nextSchedule.Item.CourseName
                    },
                QuickNotes = quickNotes
            };

            return View(model);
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

        private static string GetEnglishDayOfWeek(DayOfWeek dayOfWeek)
        {
            return dayOfWeek switch
            {
                DayOfWeek.Monday => "Monday",
                DayOfWeek.Tuesday => "Tuesday",
                DayOfWeek.Wednesday => "Wednesday",
                DayOfWeek.Thursday => "Thursday",
                DayOfWeek.Friday => "Friday",
                DayOfWeek.Saturday => "Saturday",
                DayOfWeek.Sunday => "Sunday",
                _ => ""
            };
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

        private static DateOnly GetStartOfWeek(DateOnly date)
        {
            var dayOfWeek = date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
            return date.AddDays(1 - dayOfWeek);
        }

        private static DateOnly GetDateInCurrentWeek(DateOnly today, string dayOfWeek)
        {
            var startOfWeek = GetStartOfWeek(today);
            return startOfWeek.AddDays(GetDayOrder(dayOfWeek) - 1);
        }
    }
}
