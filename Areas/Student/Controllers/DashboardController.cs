using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Student.Models.Dashboard;
using TTTA.Models;

namespace TTTA.Areas.Student.Controllers
{
    [Area("Student")]
    public class DashboardController : Controller
    {
        private readonly DataContext _context;

        public DashboardController(DataContext dataContext)
        {
            _context = dataContext;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var user = await GetCurrentStudentUserAsync();
            if (user == null)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            var today = DateOnly.FromDateTime(DateTime.Now);
            var startOfWeek = GetStartOfWeek(today);
            var endOfWeek = startOfWeek.AddDays(6);
            var student = await _context.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.UserId == user.Id);

            var schedules = student == null
                ? new List<StudentDashboardScheduleResponse>()
                : await LoadWeekSchedulesAsync(student.Id, startOfWeek, endOfWeek);

            var progress = student == null
                ? new DashboardProgress()
                : await LoadProgressAsync(student.Id, today);

            var todaySchedules = schedules
                .Where(t => t.StudyDate == today)
                .OrderBy(t => t.StartTime)
                .ToList();

            var nextSchedule = schedules
                .Where(t => t.StartDateTime >= DateTime.Now)
                .OrderBy(t => t.StartDateTime)
                .FirstOrDefault();

            var courseIds = schedules
                .Select(t => t.CourseId)
                .Where(t => t > 0)
                .Distinct()
                .ToList();

            var model = new StudentDashboardViewModel
            {
                HasStudentProfile = student != null,
                NextSchedule = nextSchedule,
                WeekHighlights = schedules.Take(3).ToList(),
                TodaySchedules = todaySchedules,
                RecommendedCourses = await LoadRecommendedCoursesAsync(courseIds),
                QuickActions = BuildQuickActions(),
                Summary = new StudentDashboardSummaryResponse
                {
                    StudentName = user.FullName,
                    ActiveCourseCount = progress.ActiveCourseCount,
                    ActiveClassCount = progress.ActiveClassCount,
                    TodaySessionCount = todaySchedules.Count,
                    PendingRegistrationCount = schedules.Count(t => t.IsPendingRegistration),
                    ImportantNoticeCount = todaySchedules.Count + schedules.Count(t => t.IsPendingRegistration),
                    AttendancePercent = progress.AttendancePercent,
                    CourseProgressPercent = progress.ProgressPercent,
                    CompletedSessionCount = progress.CompletedSessionCount,
                    TotalSessionCount = progress.TotalSessionCount,
                    AttendanceText = progress.AttendanceTotal == 0
                        ? "Chưa có dữ liệu điểm danh"
                        : progress.AttendedCount + "/" + progress.AttendanceTotal + " buổi có mặt",
                    CourseProgressText = progress.TotalSessionCount == 0
                        ? "Chưa có tiến độ"
                        : progress.CompletedSessionCount + "/" + progress.TotalSessionCount + " buổi đã hoàn thành",
                    NextSessionTime = nextSchedule?.StartTime.ToString("HH:mm") ?? "Chưa có lịch",
                    NextSessionTitle = nextSchedule?.CourseName ?? "Chưa có buổi học sắp tới",
                    NextSessionMeta = nextSchedule == null ? "Theo dõi lịch học tại đây" : nextSchedule.DayText + " - " + nextSchedule.TimeText,
                    StatusText = progress.ActiveClassCount > 0 ? "Đang học" : "Chờ xếp lớp"
                }
            };

            model.Metrics = BuildMetrics(model.Summary);
            model.Notifications = BuildNotifications(model);
            model.TodayMilestones = BuildTodayMilestones(todaySchedules);

            return View(model);
        }

        private async Task<List<StudentDashboardScheduleResponse>> LoadWeekSchedulesAsync(long studentId, DateOnly startOfWeek, DateOnly endOfWeek)
        {
            var now = DateTime.Now;
            var rows = await _context.Enrollments
                .AsNoTracking()
                .Where(t => t.StudentId == studentId && t.Status != "Inactive" && t.Status != "Cancelled")
                .Join(
                    _context.Classes.AsNoTracking(),
                    enrollment => enrollment.ClassId,
                    classRow => classRow.Id,
                    (enrollment, classRow) => new { classRow })
                .Join(
                    _context.CourseSchedules.AsNoTracking(),
                    item => item.classRow.ScheduleGroupId,
                    schedule => schedule.ScheduleGroupId,
                    (item, schedule) => new { item.classRow, ScheduleGroupId = item.classRow.ScheduleGroupId, schedule })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.classRow.CourseId,
                    course => course.Id,
                    (item, course) => new { item.classRow, item.ScheduleGroupId, item.schedule, course })
                .Join(
                    _context.Rooms.AsNoTracking(),
                    item => item.classRow.RoomId,
                    room => room.Id,
                    (item, room) => new
                    {
                        item.classRow.Id,
                        item.classRow.ClassName,
                        item.classRow.TeacherId,
                        item.classRow.StartDate,
                        item.ScheduleGroupId,
                        item.schedule.DayOfWeek,
                        item.schedule.StartTime,
                        item.schedule.EndTime,
                        CourseId = item.course.Id,
                        item.course.CourseName,
                        item.course.CourseCode,
                        item.course.EndDate,
                        room.RoomCode,
                        room.RoomName
                    })
                .ToListAsync();

            var classIds = rows.Select(t => t.Id).Distinct().ToList();
            var teacherRows = classIds.Count == 0
                ? new List<TeacherLookupRow>()
                : await _context.Classes
                    .AsNoTracking()
                    .Where(t => classIds.Contains(t.Id) && t.TeacherId > 0)
                    .Join(
                        _context.Teachers.AsNoTracking().Include(t => t.User),
                        classes => classes.TeacherId,
                        teacher => teacher.Id,
                        (classes, teacher) => new TeacherLookupRow
                        {
                            ClassId = classes.Id,
                            TeacherName = teacher.User.FullName
                        })
                    .ToListAsync();

            var teacherLookup = teacherRows
                .GroupBy(t => t.ClassId)
                .ToDictionary(t => t.Key, t => t.Select(x => x.TeacherName).FirstOrDefault() ?? "Chưa phân công");

            var result = rows
                .Select(row =>
                {
                    var dayOfWeek = NormalizeDayOfWeek(row.DayOfWeek);
                    var studyDate = GetDateInWeek(startOfWeek, dayOfWeek);

                    if (studyDate < startOfWeek ||
                        studyDate > endOfWeek ||
                        studyDate < row.StartDate ||
                        row.EndDate.HasValue && studyDate > DateOnly.FromDateTime(row.EndDate.Value))
                    {
                        return null;
                    }

                    return BuildScheduleItem(
                        row.Id,
                        row.CourseId,
                        row.ScheduleGroupId,
                        row.ClassName,
                        row.CourseName,
                        row.CourseCode,
                        dayOfWeek,
                        studyDate,
                        row.StartTime,
                        row.EndTime,
                        BuildRoomText(row.RoomCode, row.RoomName),
                        teacherLookup.GetValueOrDefault(row.Id, "Chưa phân công"),
                        false,
                        now);
                })
                .Where(t => t != null)
                .Select(t => t!)
                .ToList();

            result.AddRange(await LoadPendingSchedulesAsync(studentId, result.Select(t => t.ScheduleGroupId).ToHashSet(), startOfWeek, endOfWeek));

            return result
                .OrderBy(t => t.StartDateTime)
                .ThenBy(t => t.CourseName)
                .ToList();
        }

        private async Task<List<StudentDashboardScheduleResponse>> LoadPendingSchedulesAsync(long studentId, HashSet<long> enrolledScheduleGroupIds, DateOnly startOfWeek, DateOnly endOfWeek)
        {
            var now = DateTime.Now;
            var registeredGroupIds = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(t => t.StudentId == studentId && t.Status != "Cancelled")
                .Select(t => t.CourseScheduleGroupId)
                .ToListAsync();

            var scheduleGroupIds = registeredGroupIds
                .Where(t => !enrolledScheduleGroupIds.Contains(t))
                .Distinct()
                .ToList();

            if (scheduleGroupIds.Count == 0)
            {
                return new List<StudentDashboardScheduleResponse>();
            }

            var rows = await _context.CourseScheduleGroups
                .AsNoTracking()
                .Where(t => scheduleGroupIds.Contains(t.Id))
                .Join(
                    _context.Courses.AsNoTracking(),
                    group => group.CourseId,
                    course => course.Id,
                    (group, course) => new { group, course })
                .Join(
                    _context.CourseSchedules.AsNoTracking(),
                    item => item.group.Id,
                    schedule => schedule.ScheduleGroupId,
                    (item, schedule) => new
                    {
                        ScheduleGroupId = item.group.Id,
                        item.group.GroupName,
                        CourseId = item.course.Id,
                        item.course.CourseName,
                        item.course.CourseCode,
                        item.course.EndDate,
                        schedule.DayOfWeek,
                        schedule.StartTime,
                        schedule.EndTime
                    })
                .ToListAsync();

            return rows
                .Select(row =>
                {
                    var dayOfWeek = NormalizeDayOfWeek(row.DayOfWeek);
                    var studyDate = GetDateInWeek(startOfWeek, dayOfWeek);

                    if (studyDate < startOfWeek ||
                        studyDate > endOfWeek ||
                        row.EndDate.HasValue && studyDate > DateOnly.FromDateTime(row.EndDate.Value))
                    {
                        return null;
                    }

                    return BuildScheduleItem(
                        0,
                        row.CourseId,
                        row.ScheduleGroupId,
                        string.IsNullOrWhiteSpace(row.GroupName) ? row.CourseName : row.GroupName,
                        row.CourseName,
                        row.CourseCode,
                        dayOfWeek,
                        studyDate,
                        row.StartTime,
                        row.EndTime,
                        "Chưa xếp phòng",
                        "Chưa phân công",
                        true,
                        now);
                })
                .Where(t => t != null)
                .Select(t => t!)
                .ToList();
        }

        private async Task<DashboardProgress> LoadProgressAsync(long studentId, DateOnly today)
        {
            var classCourseRows = await _context.Enrollments
                .AsNoTracking()
                .Where(t => t.StudentId == studentId && t.Status != "Inactive" && t.Status != "Cancelled")
                .Join(
                    _context.Classes.AsNoTracking(),
                    enrollment => enrollment.ClassId,
                    classRow => classRow.Id,
                    (enrollment, classRow) => new { ClassId = classRow.Id, classRow.CourseId })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.CourseId,
                    course => course.Id,
                    (item, course) => new { item.ClassId, item.CourseId, course.Duration })
                .ToListAsync();

            var classIds = classCourseRows.Select(t => t.ClassId).Distinct().ToList();
            if (classIds.Count == 0)
            {
                return new DashboardProgress();
            }

            var sessions = await _context.ClassSessions
                .AsNoTracking()
                .Where(t => t.ClassId.HasValue && classIds.Contains(t.ClassId.Value) && t.StudyDate <= today)
                .ToListAsync();

            var sessionIds = sessions.Select(t => t.Id).ToList();
            var attendances = sessionIds.Count == 0
                ? new List<Attendances>()
                : await _context.Attendances
                    .AsNoTracking()
                    .Where(t => t.StudentId == studentId && sessionIds.Contains(t.ClassSessionId))
                    .ToListAsync();

            var completedSessionCount = attendances.Select(t => t.ClassSessionId).Distinct().Count();
            var totalSessionCount = Math.Max(classCourseRows.Sum(t => t.Duration), sessions.Count);
            var attendedCount = attendances.Count(t => t.Status == "Present" || t.Status == "Late" || t.Status == "Excused");

            return new DashboardProgress
            {
                ActiveClassCount = classIds.Count,
                ActiveCourseCount = classCourseRows.Select(t => t.CourseId).Distinct().Count(),
                CompletedSessionCount = completedSessionCount,
                TotalSessionCount = totalSessionCount,
                ProgressPercent = totalSessionCount == 0 ? 0 : ClampPercent(completedSessionCount * 100 / totalSessionCount),
                AttendedCount = attendedCount,
                AttendanceTotal = attendances.Count,
                AttendancePercent = attendances.Count == 0 ? 0 : ClampPercent(attendedCount * 100 / attendances.Count)
            };
        }

        private async Task<List<StudentDashboardCourseResponse>> LoadRecommendedCoursesAsync(List<long> excludedCourseIds)
        {
            return await _context.Courses
                .AsNoTracking()
                .Where(t =>
                    (t.Status == "OpenRegistration" || t.Status == "OpenRegistion") &&
                    !excludedCourseIds.Contains(t.Id))
                .OrderByDescending(t => t.CreatedAt)
                .ThenBy(t => t.CourseName)
                .Take(2)
                .Select(t => new StudentDashboardCourseResponse
                {
                    CourseId = t.Id,
                    CourseCode = t.CourseCode,
                    CourseName = t.CourseName,
                    Description = t.Description,
                    Level = t.Level,
                    StatusText = "Tuyển sinh",
                    StatusClass = "rounded-full bg-primary-50 px-2.5 py-0.5 text-[10px] font-semibold text-primary-700",
                    ScheduleText = "Xem lịch trong chi tiết khóa học",
                    StartText = t.CreatedAt.HasValue ? "Mở từ " + t.CreatedAt.Value.ToString("dd/MM/yyyy") : "Đang mở",
                    FillPercent = 0
                })
                .ToListAsync();
        }

        private static StudentDashboardScheduleResponse BuildScheduleItem(
            long classId,
            long courseId,
            long scheduleGroupId,
            string className,
            string courseName,
            string courseCode,
            string dayOfWeek,
            DateOnly studyDate,
            TimeOnly startTime,
            TimeOnly endTime,
            string roomText,
            string teacherName,
            bool isPending,
            DateTime now)
        {
            var startDateTime = studyDate.ToDateTime(startTime);
            var endDateTime = studyDate.ToDateTime(endTime);

            return new StudentDashboardScheduleResponse
            {
                ClassId = classId,
                CourseId = courseId,
                ScheduleGroupId = scheduleGroupId,
                ClassName = className,
                CourseName = courseName,
                CourseCode = courseCode,
                DayOfWeek = dayOfWeek,
                DayText = TranslateDay(dayOfWeek),
                DayOrder = GetDayOrder(dayOfWeek),
                StudyDate = studyDate,
                StudyDateText = studyDate.ToString("dd/MM/yyyy"),
                StartTime = startTime,
                EndTime = endTime,
                StartDateTime = startDateTime,
                EndDateTime = endDateTime,
                TimeText = startTime.ToString("HH:mm") + " - " + endTime.ToString("HH:mm"),
                RoomText = roomText,
                TeacherName = teacherName,
                NoteText = isPending ? "Đã đăng ký, chờ trung tâm xếp lớp." : "Đến lớp trước 10 phút.",
                StatusText = isPending ? "Chờ xếp lớp" : startDateTime >= now ? "Sắp học" : endDateTime >= now ? "Đang học" : "Đã học",
                StatusClass = isPending ? "rounded-full bg-blue-50 px-2.5 py-0.5 text-[10px] font-semibold text-blue-700" : "rounded-full bg-emerald-50 px-2.5 py-0.5 text-[10px] font-semibold text-emerald-700",
                CardClass = GetCardClass(dayOfWeek),
                IsPendingRegistration = isPending
            };
        }

        private async Task<Users?> GetCurrentStudentUserAsync()
        {
            var role = HttpContext.Session.GetString("StudentRole");
            if (role != "Student")
            {
                TempData["ToastMessage"] = "Phiên đăng nhập không hợp lệ.";
                TempData["ToastType"] = "error";
                return null;
            }

            var studentUserIdText = HttpContext.Session.GetString("StudentId");
            if (string.IsNullOrWhiteSpace(studentUserIdText) || !long.TryParse(studentUserIdText, out var studentUserId))
            {
                TempData["ToastMessage"] = "Không xác định được học viên hiện tại.";
                TempData["ToastType"] = "error";
                return null;
            }

            return await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == studentUserId && t.Role == "Student");
        }

        private static List<StudentDashboardMetricResponse> BuildMetrics(StudentDashboardSummaryResponse summary)
        {
            return new List<StudentDashboardMetricResponse>
            {
                new StudentDashboardMetricResponse
                {
                    Title = "Khóa đang học",
                    Value = summary.ActiveCourseCount.ToString("00"),
                    Description = summary.ActiveClassCount + " lớp đang hoạt động",
                    BadgeText = summary.StatusText,
                    BadgeClass = "bg-blue-50 text-blue-700",
                    IconClass = "bg-blue-50 text-blue-700"
                },
                new StudentDashboardMetricResponse
                {
                    Title = "Hôm nay",
                    Value = summary.TodaySessionCount.ToString("00"),
                    Description = "Buổi học cần chuẩn bị",
                    BadgeText = "Hôm nay",
                    BadgeClass = "bg-emerald-50 text-emerald-700",
                    IconClass = "bg-emerald-50 text-emerald-700"
                },
                new StudentDashboardMetricResponse
                {
                    Title = "Tiến độ",
                    Value = summary.CourseProgressPercent + "%",
                    Description = summary.CourseProgressText,
                    BadgeText = "Khóa học",
                    BadgeClass = "bg-violet-50 text-violet-700",
                    IconClass = "bg-violet-50 text-violet-700"
                },
                new StudentDashboardMetricResponse
                {
                    Title = "Chuyên cần",
                    Value = summary.AttendancePercent + "%",
                    Description = summary.AttendanceText,
                    BadgeText = "Điểm danh",
                    BadgeClass = "bg-amber-50 text-amber-700",
                    IconClass = "bg-amber-50 text-amber-700"
                }
            };
        }

        private static List<StudentDashboardQuickActionResponse> BuildQuickActions()
        {
            return new List<StudentDashboardQuickActionResponse>
            {
                new StudentDashboardQuickActionResponse { Title = "Lịch học", Description = "Xem lịch tuần", Area = "Student", Controller = "Schedule", Action = "Index" },
                new StudentDashboardQuickActionResponse { Title = "Khóa học", Description = "Xem khóa đang mở", Area = "Student", Controller = "Course", Action = "Index" },
                new StudentDashboardQuickActionResponse { Title = "Hồ sơ", Description = "Thông tin cá nhân", Area = "Student", Controller = "Profile", Action = "Index" }
            };
        }

        private static List<StudentDashboardNotificationResponse> BuildNotifications(StudentDashboardViewModel model)
        {
            var items = new List<StudentDashboardNotificationResponse>();

            if (model.NextSchedule != null)
            {
                items.Add(new StudentDashboardNotificationResponse
                {
                    Title = "Buổi học tiếp theo",
                    Description = model.NextSchedule.CourseName + " - " + model.NextSchedule.TimeText,
                    CardClass = "bg-slate-50",
                    IsImportant = model.TodaySchedules.Any()
                });
            }

            if (model.Summary.PendingRegistrationCount > 0)
            {
                items.Add(new StudentDashboardNotificationResponse
                {
                    Title = "Lịch chờ xếp lớp",
                    Description = "Có " + model.Summary.PendingRegistrationCount + " lịch đã đăng ký đang chờ xác nhận.",
                    CardClass = "bg-blue-50",
                    IsImportant = true
                });
            }

            if (!items.Any())
            {
                items.Add(new StudentDashboardNotificationResponse
                {
                    Title = "Không có thông báo mới",
                    Description = "Các cập nhật quan trọng sẽ hiển thị tại đây.",
                    CardClass = "bg-slate-50"
                });
            }

            return items;
        }

        private static List<StudentDashboardTimelineResponse> BuildTodayMilestones(List<StudentDashboardScheduleResponse> todaySchedules)
        {
            if (!todaySchedules.Any())
            {
                return new List<StudentDashboardTimelineResponse>
                {
                    new StudentDashboardTimelineResponse
                    {
                        TimeText = "Hôm nay",
                        Title = "Không có lịch học",
                        Description = "Bạn có thể xem lại lịch tuần hoặc khóa học đang mở.",
                        IconClass = "bg-slate-100 text-slate-700"
                    }
                };
            }

            return todaySchedules
                .Select(t => new StudentDashboardTimelineResponse
                {
                    TimeText = t.TimeText,
                    Title = t.CourseName,
                    Description = t.RoomText,
                    IconClass = "bg-primary-50 text-primary-700"
                })
                .ToList();
        }

        private static string NormalizeDayOfWeek(string? dayOfWeek)
        {
            return (dayOfWeek ?? "").Trim().ToLowerInvariant() switch
            {
                "monday" or "thứ 2" or "thứ hai" or "thu 2" => "Monday",
                "tuesday" or "thứ 3" or "thứ ba" or "thu 3" => "Tuesday",
                "wednesday" or "thứ 4" or "thứ tư" or "thu 4" => "Wednesday",
                "thursday" or "thứ 5" or "thứ năm" or "thu 5" => "Thursday",
                "friday" or "thứ 6" or "thứ sáu" or "thu 6" => "Friday",
                "saturday" or "thứ 7" or "thứ bảy" or "thu 7" => "Saturday",
                "sunday" or "chủ nhật" or "chu nhat" => "Sunday",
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

        private static string TranslateDay(string dayOfWeek)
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
                _ => "Chưa cập nhật"
            };
        }

        private static DateOnly GetStartOfWeek(DateOnly date)
        {
            var dayOfWeek = date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
            return date.AddDays(1 - dayOfWeek);
        }

        private static DateOnly GetDateInWeek(DateOnly startOfWeek, string dayOfWeek)
        {
            var order = GetDayOrder(dayOfWeek);
            return order == 99 ? startOfWeek : startOfWeek.AddDays(order - 1);
        }

        private static string BuildRoomText(string roomCode, string roomName)
        {
            if (!string.IsNullOrWhiteSpace(roomCode))
            {
                return "Phòng " + roomCode.Trim();
            }

            return string.IsNullOrWhiteSpace(roomName) ? "Chưa xếp phòng" : roomName.Trim();
        }

        private static string GetCardClass(string dayOfWeek)
        {
            return GetDayOrder(dayOfWeek) switch
            {
                1 => "border-blue-200 bg-blue-50",
                2 => "border-cyan-200 bg-cyan-50",
                3 => "border-emerald-200 bg-emerald-50",
                4 => "border-violet-200 bg-violet-50",
                5 => "border-amber-200 bg-amber-50",
                6 => "border-fuchsia-200 bg-fuchsia-50",
                _ => "border-slate-200 bg-slate-50"
            };
        }

        private static int ClampPercent(int value)
        {
            if (value < 0)
            {
                return 0;
            }

            return value > 100 ? 100 : value;
        }

        private class DashboardProgress
        {
            public int ActiveClassCount { get; set; }
            public int ActiveCourseCount { get; set; }
            public int CompletedSessionCount { get; set; }
            public int TotalSessionCount { get; set; }
            public int ProgressPercent { get; set; }
            public int AttendedCount { get; set; }
            public int AttendanceTotal { get; set; }
            public int AttendancePercent { get; set; }
        }

        private class TeacherLookupRow
        {
            public long ClassId { get; set; }
            public string TeacherName { get; set; } = "";
        }
    }
}
